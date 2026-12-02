using System.Threading.RateLimiting;
using System.IdentityModel.Tokens.Jwt;
using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Infrastructure;
using Duo.Infrastructure.Identity;
using Duo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

var migrateOnly = args.Length == 1 && args[0] == "--duo-migrate";
var builder = WebApplication.CreateBuilder(migrateOnly ? Array.Empty<string>() : args);

// PostgreSQL

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string nao configurada.");

// Explicit operational command, never invoked by normal web startup.
// Only the three reviewed additive migrations are permitted on an existing database.
if (migrateOnly)
{
    await using var db = new DuoDbContext(new DbContextOptionsBuilder<DuoDbContext>()
        .UseNpgsql(connectionString).Options);
    var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
    var allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        "20261202123016_PublicReleaseV1",
        "20261202140915_PlanningSupportV1",
        "20261202143155_ReminderPreferencesV1"
    };
    if (!applied.Contains("20261130202802_InitialCreate") || pending.Any(m => !allowed.Contains(m)))
        throw new InvalidOperationException("Schema inicial ausente ou migration nao autorizada.");
    if (pending.Length != 0)
        await db.Database.MigrateAsync();
    if ((await db.Database.GetPendingMigrationsAsync()).Any())
        throw new InvalidOperationException("Schema incompleto.");
    Console.WriteLine("DUO: schema atualizado.");
    return;
}

builder.Services.AddInfrastructure(connectionString);

// Identity

var protection = builder.Services.AddDataProtection().SetApplicationName("DUO.Accounts.v1");
var keyPath = builder.Configuration["DataProtection:KeyPath"];
if (!string.IsNullOrWhiteSpace(keyPath))
{
    Directory.CreateDirectory(keyPath);
    protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
}
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromMinutes(30));
builder.Services.AddHttpClient<AccountEmail>(client => client.Timeout = TimeSpan.FromSeconds(12))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.AddIdentityCore<ApplicationUser>()
    .AddSignInManager();

// JWT

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "JWT Key nao configurada.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "JWT Issuer nao configurado.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "JWT Audience nao configurado.");

var signingKey = Convert.FromBase64String(jwtKey);

if (signingKey.Length < 32)
{
    throw new InvalidOperationException(
        "Chave JWT muito curta.");
}

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        options.SaveToken = false;
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var subject = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                var version = principal?.FindFirst(AccountSession.ClaimType)?.Value;
                if (!Guid.TryParse(subject, out var id) || string.IsNullOrEmpty(version))
                {
                    context.Fail("Invalid session.");
                    return;
                }
                var db = context.HttpContext.RequestServices.GetRequiredService<DuoDbContext>();
                var account = await db.Users.AsNoTracking().Where(u => u.DomainUserId == id && u.DomainUser.IsActive)
                    .Select(u => new { u.SecurityStamp, u.EmailConfirmed }).SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                if (account == null || !AccountSession.Matches(account.SecurityStamp, version) ||
                    (builder.Configuration.GetValue<bool>("Duo:RequireVerifiedEmail") && !account.EmailConfirmed))
                    context.Fail("Invalid session.");
            }
        };

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtIssuer,
                ValidAudience = jwtAudience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(signingKey),

                ValidAlgorithms = new[]
                {
                    SecurityAlgorithms.HmacSha256
                },

                ClockSkew = TimeSpan.Zero
            };
    });

builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddSingleton<AccountMailThrottle>();

builder.Services.AddSingleton<PrivatePhotos>();
builder.Services.AddHttpClient<StripeBilling>(client => client.Timeout = TimeSpan.FromSeconds(12))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<BillingAccess>();
builder.Services.AddScoped<AccountErasure>();
builder.Services.AddHttpClient("BillReminders", client => client.Timeout=TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
builder.Services.AddHostedService<BillReminderWorker>();
builder.Services.AddSingleton<OwnerAdmin>();
builder.Services.AddHttpClient("AdminAccess", client => client.Timeout = TimeSpan.FromSeconds(5))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<AdminAccessGate>(sp => new AdminAccessGate(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("AdminAccess"),
    sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IWebHostEnvironment>()));
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("OwnerAdmin", policy => policy.RequireAuthenticatedUser().RequireAssertion(async context =>
        context.Resource is HttpContext http &&
        http.RequestServices.GetRequiredService<OwnerAdmin>().IsOwner(context.User) &&
        await http.RequestServices.GetRequiredService<AdminAccessGate>().Allowed(http)));
});

builder.Services.AddControllers();

builder.Services.AddOpenApi();

// Limitacao de requisicoes de autenticacao

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("insights", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("goals", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("bills", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("photos", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("cards", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("admin", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("admin-unlock", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(5), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("billing-action", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("membership", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("email", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));

    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Railway terminates HTTPS at the edge. Only bypass redirection when
// explicitly configured for that trusted deployment topology.
if (!builder.Configuration.GetValue<bool>("Duo:BehindHttpsProxy"))
{
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    if (context.Request.Path.StartsWithSegments("/api"))
        context.Response.Headers.CacheControl = "no-store";
    await next();
});

app.UseDefaultFiles();
var contentTypes = new FileExtensionContentTypeProvider();
contentTypes.Mappings[".webmanifest"] = "application/manifest+json";
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypes,
    OnPrepareResponse = context =>
    {
        // Avoid stale app entry points and never store private responses.
        context.Context.Response.Headers.CacheControl = "no-cache";
    }
});

app.UseRouting();

app.UseAuthentication();

app.UseRateLimiter();

app.UseAuthorization();

// Subscription enforcement is opt-in only after billing validation.
// Unpaid accounts retain read-only history, account security and privacy controls.
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var method = context.Request.Method;
    var exempt = !path.StartsWithSegments("/api") ||
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) ||
        path.StartsWithSegments("/api/auth") || path.StartsWithSegments("/api/account") ||
        path.StartsWithSegments("/api/membership") || path.StartsWithSegments("/api/admin") ||
        (HttpMethods.IsDelete(method) && path.StartsWithSegments("/api/photos")) ||
        (HttpMethods.IsPut(method) && path.Equals(new PathString("/api/couples/privacy"), StringComparison.OrdinalIgnoreCase)) ||
        (HttpMethods.IsPost(method) && (path.Equals(new PathString("/api/couples/cancel"), StringComparison.OrdinalIgnoreCase) ||
            (path.StartsWithSegments("/api/couples") && path.Value!.EndsWith("/end", StringComparison.OrdinalIgnoreCase))));
    if (!exempt && context.User.Identity?.IsAuthenticated == true)
    {
        var access = context.RequestServices.GetRequiredService<BillingAccess>();
        if (!Guid.TryParse(context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ||
            !await access.CanUse(id, context.RequestAborted))
        {
            context.Response.StatusCode = 402;
            await context.Response.WriteAsJsonAsync(new { message = "Ative ou renove sua assinatura para realizar novas operacoes. Consulte Planos.", code = "SUBSCRIPTION_REQUIRED" }, context.RequestAborted);
            return;
        }
    }
    await next();
});

app.MapControllers();

app.MapGet("/health", () => Results.Ok(new
{
    application = "DUO",
    status = "Online",
    timestamp = DateTime.UtcNow
}));

// Readiness verifies DB connectivity without returning connection details.
app.MapGet("/ready", async (DuoDbContext db, CancellationToken ct) =>
{
    try
    {
        if (await db.Database.CanConnectAsync(ct) &&
            !(await db.Database.GetPendingMigrationsAsync(ct)).Any())
            return Results.Ok(new { status = "Ready" });
    }
    catch (Exception) when (!ct.IsCancellationRequested)
    {
        // Do not expose DB error details in public health responses.
    }
    return Results.StatusCode(503);
});

app.Run();

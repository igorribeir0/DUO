using Duo.Infrastructure.Identity;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Duo.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<DuoDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;

            options.Password.RequiredLength = 6;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireNonAlphanumeric = false;

            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan =
                TimeSpan.FromMinutes(15);
        })
        .AddRoles<IdentityRole<Guid>>()
        .AddEntityFrameworkStores<DuoDbContext>()
        .AddDefaultTokenProviders()
        .AddPasswordValidator<DuoPasswordValidator>();

        return services;
    }
}

public sealed class DuoPasswordValidator : IPasswordValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        if (password is null || password.Length < 6 || !password.Any(char.IsLetter) || !password.Any(char.IsAsciiDigit))
            return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "DuoPasswordFormat", Description = "Use pelo menos 6 caracteres, uma letra e um numero." }));
        return Task.FromResult(IdentityResult.Success);
    }
}

using System.ComponentModel.DataAnnotations;
using System.Data;
using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Infrastructure.Identity;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerAdmin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting("admin")]
[Route("api/admin")]
public sealed class AdminController(DuoDbContext db, OwnerAdmin admin, SignInManager<ApplicationUser> signIn,
    UserManager<ApplicationUser> users, AccountEmail mail, AccountMailThrottle throttle) : ControllerBase
{
    public sealed record UnlockRequest([Required, StringLength(128)] string Password,
        [Required, RegularExpression("^[0-9]{6}$")] string Code);
    public sealed record SearchRequest([StringLength(150)] string? Query, int Page,
        [Required, StringLength(250, MinimumLength = 8)] string Reason);
    public sealed record ReasonRequest([Required, StringLength(250, MinimumLength = 8)] string Reason);

    private string? AdminToken => Request.Headers["X-Duo-Admin-Session"].Count == 1
        ? Request.Headers["X-Duo-Admin-Session"].ToString() : null;
    private bool Allowed => admin.Authorized(User, AdminToken);
    private bool ValidReason(string reason) => !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length >= 8 &&
        reason.Length <= 250 && !reason.Any(char.IsControl);
    private IActionResult AuditUnavailable() => StatusCode(503, new { message = "Auditoria indisponivel. Operacao bloqueada." });

    [HttpGet("status")]
    public IActionResult Status() => Ok(new { available = true, unlocked = Allowed });

    [HttpPost("unlock")]
    [EnableRateLimiting("admin-unlock")]
    public async Task<IActionResult> Unlock(UnlockRequest request, CancellationToken ct)
    {
        if (!admin.TakeAttempt()) return StatusCode(429, new { message = "Limite de tentativas. Tente mais tarde." });
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        var account = await db.Users.SingleOrDefaultAsync(u => u.DomainUserId == id.Value && u.DomainUser.IsActive, ct);
        if (!await admin.AuditAsync(User, "unlock_attempt", id, "Autenticacao administrativa", ct)) return AuditUnavailable();
        if (account == null || !(await signIn.CheckPasswordSignInAsync(account, request.Password, true)).Succeeded)
        {
            await admin.AuditAsync(User, "unlock_denied", id, "Autenticacao administrativa", ct);
            return Unauthorized(new { message = "Autenticacao administrativa invalida." });
        }
        var session = admin.Unlock(User, request.Code);
        if (session == null)
        {
            await admin.AuditAsync(User, "unlock_denied", id, "Autenticacao administrativa", ct);
            return Unauthorized(new { message = "Autenticacao administrativa invalida." });
        }
        if (!await admin.AuditAsync(User, "unlock_success", id, "Autenticacao administrativa", ct))
        {
            admin.Close(User, session.Value.Token);
            return AuditUnavailable();
        }
        return Ok(new { token = session.Value.Token, expiresAt = session.Value.Expires });
    }

    [HttpPost("lock")]
    public async Task<IActionResult> Lock(CancellationToken ct)
    {
        admin.Close(User, AdminToken);
        await admin.AuditAsync(User, "lock", null, "Sessao administrativa encerrada", ct);
        return NoContent();
    }

    [HttpPost("overview")]
    public async Task<IActionResult> Overview(ReasonRequest request, CancellationToken ct)
    {
        if (!Allowed) return Unauthorized();
        if (!ValidReason(request.Reason)) return BadRequest();
        if (!await admin.AuditAsync(User, "overview", null, request.Reason.Trim(), ct)) return AuditUnavailable();
        var today = FinanceCalendar.ToUtc(FinanceCalendar.Today);
        var result = new
        {
            accounts = await db.Users.CountAsync(ct),
            activeAccounts = await db.Users.CountAsync(u => u.DomainUser.IsActive, ct),
            confirmedAccounts = await db.Users.CountAsync(u => u.EmailConfirmed, ct),
            newToday = await db.Users.CountAsync(u => u.CreatedAt >= today, ct),
            linkedCouples = await db.Couples.CountAsync(c => c.IsActive && c.LinkedAt != null &&
                c.Members.Count(m => m.IsActive && m.User.IsActive) == 2, ct),
            wallets = await db.Wallets.CountAsync(ct),
            transactions = await db.Transactions.CountAsync(t => t.IsConfirmed, ct),
            loans = await db.Loans.CountAsync(ct),
            emailConfigured = mail.Ready
        };
        if (!Allowed) return Unauthorized();
        return Ok(result);
    }

    [HttpPost("users/search")]
    public async Task<IActionResult> Search(SearchRequest request, CancellationToken ct)
    {
        if (!Allowed) return Unauthorized();
        if (!ValidReason(request.Reason) || request.Page < 1 || request.Page > 10000) return BadRequest();
        if (!await admin.AuditAsync(User, "search_users", null, request.Reason.Trim(), ct)) return AuditUnavailable();
        // LINQ translates captured terms to SQL parameters. No raw SQL, column names or expressions from the client.
        var term = (request.Query ?? "").Trim().ToUpperInvariant();
        var query = db.Users.AsNoTracking().Where(u => term == "" ||
            (u.NormalizedEmail != null && u.NormalizedEmail.Contains(term)) ||
            u.DomainUser.Name.ToUpper().Contains(term));
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Skip((request.Page - 1) * 25).Take(25).Select(u => new
            {
                userId = u.DomainUserId, name = u.DomainUser.Name, u.Email, u.EmailConfirmed,
                active = u.DomainUser.IsActive, u.CreatedAt, u.LockoutEnd
            }).ToListAsync(ct);
        if (!Allowed) return Unauthorized();
        if (!await admin.AuditAsync(User, "search_results", null, request.Reason.Trim(), ct, rows.Select(row => row.userId).ToArray()))
            return AuditUnavailable();
        if (!Allowed) return Unauthorized();
        return Ok(new { total, page = request.Page, pageSize = 25, users = rows });
    }

    [HttpPost("users/{id:guid}/details")]
    public async Task<IActionResult> Details(Guid id, ReasonRequest request, CancellationToken ct)
    {
        if (!Allowed) return Unauthorized();
        if (!ValidReason(request.Reason)) return BadRequest();
        if (!await admin.AuditAsync(User, "view_account", id, request.Reason.Trim(), ct)) return AuditUnavailable();
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        // Account/support metadata only. Never project password hashes, tokens, security stamps or unrelated third-party data.
        var account = await db.Users.AsNoTracking().Where(u => u.DomainUserId == id).Select(u => new
        {
            userId = u.DomainUserId, name = u.DomainUser.Name, u.Email, u.EmailConfirmed,
            active = u.DomainUser.IsActive, u.CreatedAt, u.DomainUser.UpdatedAt, u.LockoutEnd,
            u.AccessFailedCount, u.TwoFactorEnabled
        }).SingleOrDefaultAsync(ct);
        if (account == null) return NotFound();
        var result = new
        {
            account,
            wallets = await db.Wallets.CountAsync(w => w.UserId == id, ct),
            transactions = await db.Transactions.CountAsync(t => t.UserId == id && t.IsConfirmed, ct),
            categories = await db.Categories.CountAsync(c => c.UserId == id, ct),
            loans = await db.Loans.CountAsync(l => l.LenderUserId == id || l.BorrowerUserId == id, ct),
            linked = await db.CoupleMembers.AnyAsync(m => m.UserId == id && m.IsActive && m.Couple.IsActive &&
                m.Couple.LinkedAt != null && m.Couple.Members.Count(x => x.IsActive && x.User.IsActive) == 2, ct)
        };
        await snapshot.CommitAsync(ct);
        if (!Allowed) return Unauthorized();
        return Ok(result);
    }

    [HttpPost("users/{id:guid}/send-recovery")]
    public async Task<IActionResult> Recover(Guid id, ReasonRequest request, CancellationToken ct)
    {
        if (!Allowed) return Unauthorized();
        if (!ValidReason(request.Reason)) return BadRequest();
        if (await CurrentUser.GetActiveUserIdAsync(User, db) == id)
            return BadRequest(new { message = "Use a recuperacao normal para sua propria conta." });
        if (!await admin.AuditAsync(User, "recovery_requested", id, request.Reason.Trim(), ct)) return AuditUnavailable();
        if (!mail.Ready) return StatusCode(503, new { message = "Servico de e-mail indisponivel." });
        var account = await db.Users.SingleOrDefaultAsync(u => u.DomainUserId == id && u.DomainUser.IsActive, ct);
        if (account == null || account.TwoFactorEnabled || string.IsNullOrWhiteSpace(account.Email)) return NotFound();
        if (!throttle.TryAcquire(account.Id)) return StatusCode(429, new { message = "Aguarde antes de reenviar." });
        if (!Allowed) return Unauthorized();
        // Send only to the address already registered. No token, link or new password is returned to the administrator.
        var token = await users.GeneratePasswordResetTokenAsync(account);
        var sent = await mail.SendAsync(account.Email, token, true, ct);
        var audited = await admin.AuditAsync(User, sent ? "recovery_sent" : "recovery_failed", id, "Resultado do provedor", ct);
        if (!audited) return StatusCode(503, new { message = "Resultado nao auditado. Confira o provedor antes de repetir." });
        return sent ? Ok(new { message = "Link enviado ao e-mail cadastrado. O cliente define a nova senha." })
            : StatusCode(503, new { message = "Nao foi possivel enviar. Verifique o provedor." });
    }
}

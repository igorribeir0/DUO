using System.ComponentModel.DataAnnotations;
using System.Data;
using Duo.Api.Helpers;
using Duo.Domain.Entities;
using Npgsql;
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
    UserManager<ApplicationUser> users, AccountEmail mail, AccountMailThrottle throttle, IConfiguration configuration) : ControllerBase
{
    public sealed record UnlockRequest([Required, StringLength(128)] string Password,
        [Required, RegularExpression("^[0-9]{6}$")] string Code);
    public sealed record SearchRequest([StringLength(150)] string? Query, int Page,
        [Required, StringLength(250, MinimumLength = 8)] string Reason);
    public sealed record ReasonRequest([Required, StringLength(250, MinimumLength = 8)] string Reason);

    public sealed record MaintenanceRequest(
        [Required, StringLength(250, MinimumLength = 8)] string Reason,
        Guid ConfirmUserId);

    private string? AdminToken => Request.Headers["X-Duo-Admin-Session"].Count == 1
        ? Request.Headers["X-Duo-Admin-Session"].ToString() : null;
    private bool Allowed => admin.Authorized(User, AdminToken);
    private bool ValidReason(string reason) => !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length >= 8 &&
        reason.Length <= 250 && !reason.Any(char.IsControl);
    private IActionResult AuditUnavailable() => StatusCode(503, new { message = "Auditoria indisponivel. Operacao bloqueada." });

    [HttpGet("status")]
    public IActionResult Status() => Ok(new { available = true, unlocked = Allowed, maintenanceEnabled = MaintenanceEnabled });

    private bool CourtesyEnabled => configuration.GetValue<bool>("Duo:Admin:AllowCourtesyPasses");

    public sealed record CourtesyRequest(Guid ConfirmUserId,
        [Required, StringLength(250, MinimumLength = 8)] string Reason, int? Days, bool Permanent);

    [HttpPost("users/{id:guid}/courtesy/{operation}")]
    public async Task<IActionResult> ChangeCourtesy(Guid id, string operation, CourtesyRequest request, CancellationToken ct)
    {
        if (!Allowed) return Unauthorized();
        if (!CourtesyEnabled) return StatusCode(403, new { message = "Cortesias desabilitadas neste ambiente." });
        if (id == Guid.Empty || request.ConfirmUserId != id || !ValidReason(request.Reason) ||
            operation is not ("grant" or "revoke") ||
            (operation == "grant" && (request.Permanent ? request.Days != null : request.Days is null or < 1 or > 3650)) ||
            (operation == "revoke" && (request.Days != null || request.Permanent)))
            return BadRequest(new { message = "Confirme a conta, operacao, motivo e validade." });
        var actor = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (actor == null) return Unauthorized();
        if (!await admin.AuditAsync(User, "courtesy_" + operation + "_requested", id, request.Reason.Trim(), ct))
            return AuditUnavailable();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await db.Users.AnyAsync(x => x.DomainUserId == id && x.DomainUser.IsActive && x.EmailConfirmed, ct))
                return NotFound(new { message = "Conta ativa com e-mail confirmado nao encontrada." });
            var now = DateTimeOffset.UtcNow;
            var existing = await db.CourtesyPasses.SingleOrDefaultAsync(x => x.UserId == id && x.RevokedAt == null, ct);
            if (operation == "revoke" && existing == null)
                return Conflict(new { message = "Nenhuma cortesia aberta." });
            if (operation == "grant" && existing != null && MembershipRules.IsActive(existing.StartsAt, existing.EndsAt, existing.RevokedAt, now))
                return Conflict(new { message = "Ja existe uma cortesia ativa. Revogue antes de conceder outra." });
            if (!Allowed) return Unauthorized();
            if (existing != null)
            {
                existing.RevokedAt = now;
                existing.RevokedByUserId = actor.Value;
                existing.RevocationReason = request.Reason.Trim();
                existing.SetUpdated();
                // Release the unique unrevoked-row constraint before adding another pass.
                await db.SaveChangesAsync(ct);
            }
            if (operation == "grant")
            {
                db.CourtesyPasses.Add(new CourtesyPass { UserId = id, GrantedByUserId = actor.Value,
                    Reason = request.Reason.Trim(), StartsAt = now,
                    EndsAt = request.Days.HasValue ? now.AddDays(request.Days.Value) : null });
                await db.SaveChangesAsync(ct);
            }
            if (!Allowed) return Unauthorized();
            await transaction.CommitAsync(ct);
            var audited = await admin.AuditAsync(User, "courtesy_" + operation + "_committed", id, "Operacao persistida", CancellationToken.None);
            return Ok(new { message = audited
                ? (operation == "grant" ? "Cortesia concedida." : "Cortesia revogada.")
                : "Operacao persistida no historico de cortesias; auditoria externa indisponivel. Consulte os detalhes." });
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException ||
            (ex is PostgresException pg && pg.SqlState is "40001" or "23505" or "40P01") ||
            (ex is DbUpdateException { InnerException: PostgresException pe } && pe.SqlState is "40001" or "23505" or "40P01"))
        {
            return Conflict(new { message = "Alteracao concorrente. Consulte a conta novamente." });
        }
    }

    public sealed record ErasureRequest(Guid ConfirmRequestId,
        [Required,StringLength(250,MinimumLength=8)] string Reason);

    [HttpPost("support/{id:guid}/erase")]
    public async Task<IActionResult> EraseAccount(Guid id,ErasureRequest request,
        [FromServices] AccountErasure erasure,CancellationToken ct)
    {
        if(!Allowed)return Unauthorized();
        if(!configuration.GetValue<bool>("Duo:Admin:AllowAccountErasure"))return StatusCode(403);
        if(id!=request.ConfirmRequestId || !ValidReason(request.Reason))return BadRequest();
        var ticket=await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id && x.Kind=="deletion" && x.Status=="open",ct);
        var actor=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(ticket==null || actor==null || ticket.UserId==actor)return Conflict(new{message="Protocolo invalido ou conta proprietaria."});
        if(!await admin.AuditAsync(User,"erasure_requested",ticket.UserId,request.Reason.Trim(),ct))return AuditUnavailable();
        try
        {
            if(!await erasure.Erase(ticket.UserId,id,()=>Allowed,ct))
                return Conflict(new{message="Exclusao automatica indisponivel. Revise vinculos, cobrancas, retencao e autorizacao."});
            var audited=await admin.AuditAsync(User,"erasure_committed",ticket.UserId,"Exclusao de conta independente concluida",CancellationToken.None);
            return Ok(new{message=audited?"Conta e dados individuais removidos.":"Conta removida; auditoria final indisponivel. Revise o registro inicial."});
        }
        catch(Exception ex) when(BillingAccess.Conflict(ex) || ex is DbUpdateException ||
            ex is PostgresException pg && pg.SqlState=="23503" || ex is IOException || ex is UnauthorizedAccessException)
        { return Conflict(new{message="Exclusao interrompida. Revise dependencias e armazenamento."}); }
    }

    public sealed record SupportReviewRequest(Guid ConfirmRequestId,
        [Required,StringLength(250,MinimumLength=8)] string Reason,
        [Required,StringLength(2000,MinimumLength=10)] string Reply,
        DateTime? ExpectedUpdatedAt);

    [HttpPost("support/list")]
    public async Task<IActionResult> SupportQueue(ReasonRequest request,CancellationToken ct)
    {
        if(!Allowed)return Unauthorized();
        if(!ValidReason(request.Reason))return BadRequest();
        if(!await admin.AuditAsync(User,"support_queue",null,request.Reason.Trim(),ct))return AuditUnavailable();
        var rows=await db.SupportRequests.AsNoTracking().Where(x=>x.Status=="open")
            .OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id).Take(100)
            .Select(x=>new{x.Id,x.UserId,x.Kind,x.Message,x.Status,x.CreatedAt,x.UpdatedAt}).ToListAsync(ct);
        if(!Allowed)return Unauthorized();
        return Ok(new {tickets=rows,erasureEnabled=configuration.GetValue<bool>("Duo:Admin:AllowAccountErasure")});
    }

    [HttpPost("support/{id:guid}/reply")]
    public async Task<IActionResult> ReplySupport(Guid id,SupportReviewRequest request,CancellationToken ct)
    {
        if(!Allowed)return Unauthorized();
        if(request.ConfirmRequestId!=id || !ValidReason(request.Reason) || string.IsNullOrWhiteSpace(request.Reply) ||
            request.Reply.Trim().Length<10)return BadRequest();
        var actor=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(actor==null)return Unauthorized();
        var row=await db.SupportRequests.SingleOrDefaultAsync(x=>x.Id==id && x.Status=="open",ct);
        if(row==null)return NotFound();
        if(row.UpdatedAt!=request.ExpectedUpdatedAt)return Conflict();
        // Data erasure requires a separate verified retention and shared-history workflow.
        // Never close a deletion request merely by writing a reply.
        if(!await admin.AuditAsync(User,"support_reply_requested",row.UserId,request.Reason.Trim(),ct))return AuditUnavailable();
        if(!Allowed)return Unauthorized();
        row.Reply=request.Reply.Trim(); row.ReviewedAt=DateTimeOffset.UtcNow; row.ReviewedByUserId=actor.Value;
        if(row.Kind!="deletion")row.Status="answered";
        row.SetUpdated();
        try { await db.SaveChangesAsync(ct); }
        catch(DbUpdateConcurrencyException){return Conflict();}
        return Ok(new {message=row.Kind=="deletion"?"Resposta registrada. Exclusao ainda pendente de processamento.":"Resposta registrada."});
    }

    private bool MaintenanceEnabled => configuration.GetValue<bool>("Duo:Admin:AllowAccountMaintenance");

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
            u.AccessFailedCount, u.TwoFactorEnabled, hasPassword = u.PasswordHash != null
        }).SingleOrDefaultAsync(ct);
        if (account == null) return NotFound();
        var now = DateTimeOffset.UtcNow;
        var courtesy = await db.CourtesyPasses.AsNoTracking().Where(x => x.UserId == id && x.RevokedAt == null)
            .Select(x => new { x.StartsAt, x.EndsAt, active = x.StartsAt <= now && (x.EndsAt == null || x.EndsAt > now) })
            .SingleOrDefaultAsync(ct);
        var result = new
        {
            account,
            courtesy,
            courtesyEnabled = CourtesyEnabled && account.active && account.EmailConfirmed,
            maintenanceEnabled = MaintenanceEnabled && account.active && !account.TwoFactorEnabled &&
                account.userId != await CurrentUser.GetActiveUserIdAsync(User, db),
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

    // Owner-triggered account maintenance. Never choose, return or reveal a customer's password.
    // Explicit opt-in for an isolated development database; not an exposed production admin API.
    [HttpPost("users/{id:guid}/maintenance/{operation}")]
    public async Task<IActionResult> Maintain(Guid id, string operation, MaintenanceRequest request, CancellationToken ct)
    {
        if (!Allowed) return Unauthorized();
        if (!MaintenanceEnabled) return StatusCode(403, new { message = "Manutencao de contas desabilitada neste ambiente." });
        if (!ValidReason(request.Reason) || request.ConfirmUserId != id || id == Guid.Empty ||
            operation is not ("revoke-sessions" or "unlock-account" or "require-password-reset"))
            return BadRequest(new { message = "Confirme a conta e a operacao." });
        var actor = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (actor == null || actor == id)
            return BadRequest(new { message = "Use os controles normais para sua propria conta." });
        if (!await admin.AuditAsync(User, "maintenance_" + operation + "_requested", id, request.Reason.Trim(), ct))
            return AuditUnavailable();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var account = await db.Users.SingleOrDefaultAsync(u => u.DomainUserId == id && u.DomainUser.IsActive, ct);
        if (account == null || account.TwoFactorEnabled) return NotFound();
        if (operation == "require-password-reset")
        {
            if (!mail.Ready || !account.EmailConfirmed || string.IsNullOrWhiteSpace(account.Email))
                return BadRequest(new { message = "A redefinicao obrigatoria exige e-mail confirmado e envio configurado." });
            if (!throttle.TryAcquire(account.Id)) return StatusCode(429, new { message = "Aguarde antes de repetir." });
        }
        if (!Allowed) return Unauthorized();

        IdentityResult result;
        if (operation == "require-password-reset")
        {
            // Remove the old credential, not replace it with an administrator-known password.
            // Identity rotates its security stamp; reset token is generated only after committing.
            result = await users.RemovePasswordAsync(account);
        }
        else if (operation == "unlock-account")
        {
            account.AccessFailedCount = 0;
            account.LockoutEnd = null;
            result = await users.UpdateAsync(account);
        }
        else
        {
            result = await users.UpdateSecurityStampAsync(account);
        }
        if (!result.Succeeded)
            return Conflict(new { message = "Conta alterada ou operacao recusada. Atualize os detalhes." });
        if (!Allowed) return Unauthorized();
        if (!await admin.AuditAsync(User, "maintenance_" + operation + "_prepared", id, request.Reason.Trim(), ct))
            return AuditUnavailable();
        await transaction.CommitAsync(ct);

        bool? sent = null;
        if (operation == "require-password-reset")
        {
            // Committed changes cannot be rolled back when delivery fails. Existing recovery can be retried.
            var token = await users.GeneratePasswordResetTokenAsync(account);
            sent = await mail.SendAsync(account.Email!, token, true, CancellationToken.None);
        }
        var audited = await admin.AuditAsync(User, "maintenance_" + operation + "_committed", id,
            sent == false ? "Credencial removida; envio falhou" : "Operacao concluida", CancellationToken.None);
        if (!audited) return StatusCode(503, new { message = "Operacao aplicada; auditoria final indisponivel. Confira os detalhes antes de repetir." });
        return Ok(new
        {
            message = operation switch
            {
                "revoke-sessions" => "Sessoes anteriores revogadas.",
                "unlock-account" => "Bloqueio e tentativas falhas removidos.",
                _ => sent == true
                    ? "Senha anterior invalidada e link enviado ao e-mail cadastrado. O titular define a nova senha."
                    : "Senha anterior invalidada, mas o envio falhou. Reenvie a recuperacao ao titular."
            },
            recoverySent = sent
        });
    }
}

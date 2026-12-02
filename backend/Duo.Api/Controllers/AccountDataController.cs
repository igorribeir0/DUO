using System.Data;
using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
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
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/account")]
public sealed class AccountDataController(DuoDbContext db, SignInManager<ApplicationUser> signIn, PrivatePhotos photos) : ControllerBase
{
    public sealed record ExportRequest([Required, StringLength(128)] string Password);

    [HttpPost("export")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Export(ExportRequest request, CancellationToken ct)
    {
        var userId = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (userId == null) return Unauthorized();
        var account = await db.Users.SingleOrDefaultAsync(u => u.DomainUserId == userId.Value && u.DomainUser.IsActive, ct);
        if (account == null || account.TwoFactorEnabled) return Unauthorized();
        var password = await signIn.CheckPasswordSignInAsync(account, request.Password, lockoutOnFailure: true);
        if (!password.Succeeded)
            return BadRequest(new { message = "Senha invalida ou conta bloqueada." });

        // Read one consistent snapshot, including former relationships and canceled entries.
        // Explicit field lists prevent accidental serialization of credentials or navigation graphs.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var id = userId.Value;
        var version = User.FindFirstValue(AccountSession.ClaimType);
        var profile = await db.Users.AsNoTracking().Where(u => u.DomainUserId == id && u.DomainUser.IsActive)
            .Select(u => new { u.DomainUserId, u.DomainUser.Name, u.Email, u.EmailConfirmed,
                u.DomainUser.ProfileImageUrl, u.DomainUser.CreatedAt, u.DomainUser.UpdatedAt, u.SecurityStamp, u.BillReminderEnabled })
            .SingleOrDefaultAsync(ct);
        if (profile == null || version == null || !AccountSession.Matches(profile.SecurityStamp, version))
            return Unauthorized();

        var walletsQuery = db.Wallets.AsNoTracking().Where(w => w.UserId == id);
        var transactionsQuery = db.Transactions.AsNoTracking().Where(t => t.UserId == id && t.Wallet.UserId == id);
        var categoriesQuery = db.Categories.AsNoTracking().Where(c => c.UserId == id ||
            (c.UserId == null && transactionsQuery.Any(t => t.CategoryId == c.Id)));
        var membershipsQuery = db.CoupleMembers.AsNoTracking().Where(m => m.UserId == id);
        var loansQuery = LoanAccess.ForParticipant(db, id).AsNoTracking();
        var goalsQuery = GoalAccess.ForParticipant(db, id).AsNoTracking();
        var billsQuery = db.ScheduledBills.AsNoTracking().Where(b => b.UserId == id);
        // The synchronous download is bounded; never silently truncate a user's archive.
        if (await walletsQuery.CountAsync(ct) > 1000 ||
            await categoriesQuery.CountAsync(ct) > 5000 ||
            await transactionsQuery.CountAsync(ct) > 20000 ||
            await membershipsQuery.CountAsync(ct) > 1000 ||
            await goalsQuery.CountAsync(ct) > 1000 ||
            await db.GoalContributions.CountAsync(e => goalsQuery.Any(g => g.Id == e.GoalId), ct) > 20000 ||
            await billsQuery.CountAsync(ct) > 2400 ||
            await loansQuery.CountAsync(ct) > 1000 ||
            await db.LoanItems.CountAsync(i => loansQuery.Any(l => l.Id == i.LoanId), ct) > 10000 ||
            await db.LoanEvents.CountAsync(e => loansQuery.Any(l => l.Id == e.LoanId), ct) > 20000)
            return Conflict(new { message = "Historico acima do limite de exportacao automatica. Solicite uma exportacao assistida ao suporte." });

        var wallets = await walletsQuery.OrderBy(w => w.CreatedAt).ThenBy(w => w.Id)
            .Select(w => new { w.Id, w.Name, w.Type, w.InitialBalance, w.Currency, w.Color, w.IsActive, w.CreatedAt, w.UpdatedAt })
            .ToListAsync(ct);
        var categories = await categoriesQuery.OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new { c.Id, c.Name, c.Type, c.Icon, c.Color, c.IsDefault, c.IsActive, c.CreatedAt, c.UpdatedAt })
            .ToListAsync(ct);
        var transactions = await transactionsQuery.OrderBy(t => t.TransactionDate).ThenBy(t => t.Id)
            .Select(t => new { t.Id, t.WalletId, t.CategoryId, t.CoupleId, t.LoanId, t.TransferGroupId, t.ScheduledBillId,
                t.Description, t.Amount, t.Type, t.TransactionDate, t.Notes, t.IsShared, t.IsConfirmed, t.CreatedAt, t.UpdatedAt })
            .ToListAsync(ct);
        var relationships = await membershipsQuery.OrderBy(m => m.JoinedAt).ThenBy(m => m.Id)
            .Select(m => new { m.CoupleId, m.Couple.Name, m.JoinedAt, m.LeftAt, m.IsActive, m.Couple.LinkedAt,
                m.Couple.EndedAt, m.ShareBalance, m.ShareIncome, m.ShareExpenses })
            .ToListAsync(ct);
        var loans = await loansQuery.OrderBy(l => l.LoanDate).ThenBy(l => l.Id)
            .Select(l => new { l.Id, l.CoupleId, isLender = l.LenderUserId == id, l.Description,
                l.Notes, l.LoanDate, l.DueDate, l.Status, l.CreatedAt, l.UpdatedAt })
            .ToListAsync(ct);
        var items = await db.LoanItems.AsNoTracking().Where(i => loansQuery.Any(l => l.Id == i.LoanId))
            .OrderBy(i => i.CreatedAt).ThenBy(i => i.Id)
            .Select(i => new { i.Id, i.LoanId, i.Description, i.Amount, i.CreatedAt, i.UpdatedAt })
            .ToListAsync(ct);
        var events = await db.LoanEvents.AsNoTracking().Where(e => loansQuery.Any(l => l.Id == e.LoanId))
            .OrderBy(e => e.EventDate).ThenBy(e => e.Id)
            .Select(e => new { e.Id, e.LoanId, e.LoanItemId, e.Type, e.Amount, e.Description,
                e.EventDate, createdByMe = e.CreatedByUserId == id, e.CreatedAt, e.UpdatedAt })
            .ToListAsync(ct);

        var cards = await db.CreditCards.AsNoTracking().Where(c => c.UserId == id)
            .Select(c => new { c.Id, c.Name, c.CreditLimit, c.DueDay, c.CreatedAt, c.UpdatedAt }).ToListAsync(ct);
        var purchasesQuery = db.CardPurchases.AsNoTracking().Where(p => p.Card.UserId == id);
        if (await purchasesQuery.CountAsync(ct) > 10000 ||
            await db.CardInstallments.CountAsync(i => i.Purchase.Card.UserId == id, ct) > 40000 ||
            await db.CardBillPayments.CountAsync(p => p.Card.UserId == id, ct) > 20000)
            return Conflict(new { message = "Historico de cartoes acima do limite. Solicite uma exportacao assistida." });
        var cardPurchases = await purchasesQuery.Select(p => new { p.Id, p.CardId, p.Description, p.Amount,
            p.PurchaseDate, p.IsCancelled, p.CreatedAt, p.UpdatedAt }).ToListAsync(ct);
        var cardInstallments = await db.CardInstallments.AsNoTracking().Where(i => i.Purchase.Card.UserId == id)
            .Select(i => new { i.Id, i.PurchaseId, i.Number, i.BillMonth, i.Amount, i.CreatedAt, i.UpdatedAt }).ToListAsync(ct);
        var cardPayments = await db.CardBillPayments.AsNoTracking().Where(p => p.Card.UserId == id && p.Transaction.UserId == id)
            .Select(p => new { p.Id, p.CardId, p.BillMonth, p.TransactionId, p.Amount, p.IsCancelled, p.CreatedAt, p.UpdatedAt }).ToListAsync(ct);

        var goals = await goalsQuery.OrderBy(g => g.CreatedAt).ThenBy(g => g.Id)
            .Select(g => new { g.Id, g.Title, g.Target, g.DueDate, g.CoupleId, g.Archived,
                owner = g.OwnerUserId == id, shared = g.PartnerUserId != null, g.CreatedAt, g.UpdatedAt })
            .ToListAsync(ct);
        var contributions = await db.GoalContributions.AsNoTracking().Where(e => goalsQuery.Any(g => g.Id == e.GoalId))
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .Select(e => new { e.Id, e.GoalId, e.Amount, e.Withdrawal, mine = e.UserId == id, e.CreatedAt })
            .ToListAsync(ct);

        var bills = await billsQuery.OrderBy(b => b.DueDate).ThenBy(b => b.Id)
            .Select(b => new { b.Id, b.SeriesId, b.Occurrence, b.OccurrenceCount, b.Description, b.Amount,
                b.Type, b.CategoryId, b.DueDate, b.Cancelled, b.CreatedAt, b.UpdatedAt })
            .ToListAsync(ct);

        var avatar = await photos.ReadAsync(false, id, ct);
        var linked = await membershipsQuery.Where(m => m.IsActive && m.Couple.IsActive &&
            m.Couple.LinkedAt != null && m.Couple.Members.Count(x => x.IsActive && x.User.IsActive) == 2)
            .Select(m => (Guid?)m.CoupleId).SingleOrDefaultAsync(ct);
        var cover = linked.HasValue ? await photos.ReadAsync(true, linked.Value, ct) : null;

        var budgets = await db.MonthlyBudgets.AsNoTracking().Where(x=>x.UserId==id).OrderBy(x=>x.Month).ThenBy(x=>x.Id)
            .Select(x=>new{x.Id,x.CategoryId,x.Month,x.Limit,x.CreatedAt,x.UpdatedAt}).ToListAsync(ct);
        var support = await db.SupportRequests.AsNoTracking().Where(x=>x.UserId==id).OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id)
            .Select(x=>new{x.Id,x.Kind,x.Message,x.Status,x.Reply,x.CreatedAt,x.ReviewedAt}).ToListAsync(ct);
        var courtesy = await db.CourtesyPasses.AsNoTracking().Where(x=>x.UserId==id)
            .Select(x=>new{x.StartsAt,x.EndsAt,x.RevokedAt}).ToListAsync(ct);
        var subscriptions = await db.PaidMemberships.AsNoTracking().Where(x=>x.OwnerUserId==id || x.PartnerUserId==id)
            .Select(x=>new{x.Plan,x.MonthlyCents,x.Status,x.PaidUntil,owner=x.OwnerUserId==id,x.CreatedAt}).ToListAsync(ct);

        await snapshot.CommitAsync(ct);
        Response.Headers["Content-Disposition"] = "attachment; filename=duo-meus-dados.json";
        return Ok(new
        {
            formatVersion = 6, exportedAt = DateTime.UtcNow,
            profile = new { profile.DomainUserId, profile.Name, profile.Email, profile.EmailConfirmed,
                profile.ProfileImageUrl, profile.CreatedAt, profile.UpdatedAt, profile.BillReminderEnabled },
            wallets, categories, transactions, relationships, loans, loanItems = items, loanEvents = events, scheduledBills = bills,
            cards, cardPurchases, cardInstallments, cardPayments,
            goals, goalContributions = contributions,
            budgets, support, courtesy, subscriptions,
            photos = new { profileJpegBase64 = avatar, coupleId = linked, coupleJpegBase64 = cover },
            scope = "Dados individuais e historicos de emprestimos e metas autorizados ao participante. Valores de terceiros compartilhados no painel nao sao incluidos."
        });
    }
}

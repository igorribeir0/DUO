using System.Data;
using Duo.Api.Helpers;
using Duo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Services;

// Only independently owned data is eligible for automatic erasure.
// Billing and shared history require a separate human retention review.
public sealed class AccountErasure(DuoDbContext db, PrivatePhotos photos)
{
    public async Task<bool> HasDependencies(Guid id,CancellationToken ct)
    {
        return await db.CoupleMembers.AnyAsync(x=>x.UserId==id,ct) ||
            await db.Couples.AnyAsync(x=>x.CreatedByUserId==id,ct) ||
            await db.CoupleInvitations.AnyAsync(x=>x.InvitedByUserId==id || x.AcceptedByUserId==id,ct) ||
            await db.Loans.AnyAsync(x=>x.LenderUserId==id || x.BorrowerUserId==id,ct) ||
            await db.LoanEvents.AnyAsync(x=>x.CreatedByUserId==id,ct) ||
            await db.FinancialGoals.AnyAsync(x=>x.PartnerUserId==id || (x.OwnerUserId==id && (x.PartnerUserId!=null || x.CoupleId!=null)),ct) ||
            await db.GoalContributions.AnyAsync(x=>x.UserId==id && db.FinancialGoals.Any(g=>g.Id==x.GoalId && g.OwnerUserId!=id),ct) ||
            await db.GoalContributions.AnyAsync(x=>x.UserId!=id && db.FinancialGoals.Any(g=>g.Id==x.GoalId && g.OwnerUserId==id),ct) ||
            await db.PaidMemberships.AnyAsync(x=>x.OwnerUserId==id || x.PartnerUserId==id,ct) ||
            await db.CourtesyPasses.AnyAsync(x=>x.GrantedByUserId==id || x.RevokedByUserId==id,ct) ||
            await db.SupportRequests.AnyAsync(x=>x.ReviewedByUserId==id,ct) ||
            await db.Transactions.AnyAsync(x=>x.UserId==id && (x.IsShared || x.CoupleId!=null || x.LoanId!=null),ct);
    }

    public async Task<bool> Erase(Guid id,Guid requestId,Func<bool> stillAuthorized,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(!photos.Enabled || !stillAuthorized() || !await db.SupportRequests.AnyAsync(x=>x.Id==requestId && x.UserId==id && x.Kind=="deletion" && x.Status=="open",ct) ||
            await HasDependencies(id,ct))return false;
        // Explicit deletion order. Restrict FKs fail closed on unexpected cross-account references.
        var cards=db.CreditCards.Where(x=>x.UserId==id);
        var purchases=db.CardPurchases.Where(x=>cards.Any(c=>c.Id==x.CardId));
        var goals=db.FinancialGoals.Where(x=>x.OwnerUserId==id);
        await db.CardInstallments.Where(x=>purchases.Any(p=>p.Id==x.PurchaseId)).ExecuteDeleteAsync(ct);
        await db.CardBillPayments.Where(x=>cards.Any(c=>c.Id==x.CardId)).ExecuteDeleteAsync(ct);
        await purchases.ExecuteDeleteAsync(ct);
        await cards.ExecuteDeleteAsync(ct);
        await db.GoalContributions.Where(x=>goals.Any(g=>g.Id==x.GoalId)).ExecuteDeleteAsync(ct);
        await goals.ExecuteDeleteAsync(ct);
        await db.Transactions.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        await db.ScheduledBills.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        await db.MonthlyBudgets.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        await db.Wallets.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        await db.Categories.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        await db.CourtesyPasses.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        await db.SupportRequests.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        // Identity dependent claims, roles, logins and tokens cascade from AspNetUsers.
        await db.Users.Where(x=>x.DomainUserId==id).ExecuteDeleteAsync(ct);
        if(await db.DomainUsers.Where(x=>x.Id==id).ExecuteDeleteAsync(ct)!=1)return false;
        if(!stillAuthorized())return false;
        // Filesystem is not transactional: remove avatar before commit; a DB rollback
        // may leave the avatar missing, but must never report erased while it remains.
        if(photos.Enabled)await photos.RemoveAsync(false,id,ct);

        if(!stillAuthorized())return false;
        await tx.CommitAsync(ct);
        return true;
    }
}

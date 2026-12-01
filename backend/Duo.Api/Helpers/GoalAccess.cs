using Duo.Domain.Entities;
using Duo.Infrastructure.Persistence;

namespace Duo.Api.Helpers;

public static class GoalAccess
{
    public static IQueryable<FinancialGoal> ForParticipant(DuoDbContext db, Guid id) =>
        db.FinancialGoals.Where(g => g.OwnerUserId == id || g.PartnerUserId == id);

    public static IQueryable<FinancialGoal> Writable(DuoDbContext db, Guid id) =>
        ForParticipant(db, id).Where(g => g.PartnerUserId == null ||
            (g.CoupleId != null && db.Couples.Any(c => c.Id == g.CoupleId && c.IsActive && c.LinkedAt != null &&
                c.Members.Count(m => m.IsActive && m.User.IsActive) == 2 &&
                c.Members.Any(m => m.UserId == g.OwnerUserId && m.IsActive && m.User.IsActive) &&
                c.Members.Any(m => m.UserId == g.PartnerUserId && m.IsActive && m.User.IsActive))));

    public static bool ValidContribution(decimal target, decimal total, decimal own, decimal amount, bool withdrawal) =>
        FinanceCalendar.IsValidAmount(amount) && target > 0 && total >= 0 && own >= 0 && own <= total &&
        (withdrawal ? amount <= own : amount <= target - total);
}

using Duo.Domain.Entities;
using Duo.Infrastructure.Persistence;

namespace Duo.Api.Helpers;

public static class LoanAccess
{
    // A debt belongs to its original participants, not to their current relationship.
    // An ended relationship grants access only to the debt record, never to personal totals.
    public static IQueryable<Loan> ForParticipant(DuoDbContext db, Guid user) =>
        db.Loans.Where(l =>
            (l.LenderUserId == user || l.BorrowerUserId == user) &&
            l.Couple.LinkedAt != null &&
            l.Couple.Members.Any(m => m.UserId == user &&
                ((l.Couple.IsActive && m.IsActive) ||
                 (!l.Couple.IsActive && l.Couple.EndedAt != null && m.LeftAt != null))) &&
            (l.Couple.IsActive
                ? l.Couple.Members.Count(m => m.IsActive && m.User.IsActive) == 2
                : l.Couple.EndedAt != null));
}

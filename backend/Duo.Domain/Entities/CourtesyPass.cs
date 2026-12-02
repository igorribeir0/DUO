using Duo.Domain.Common;

namespace Duo.Domain.Entities;

// Independent of paid subscriptions: revoking a courtesy must never cancel a payment.
public sealed class CourtesyPass : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid GrantedByUserId { get; set; }
    public string Reason { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedByUserId { get; set; }
    public string? RevocationReason { get; set; }
}

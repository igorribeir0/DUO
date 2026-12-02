using Duo.Domain.Common;

namespace Duo.Domain.Entities;

// Billing relationship is independent of Couple/CoupleMember and financial-data permissions.
public sealed class PaidMembership : BaseEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid? PartnerUserId { get; set; }
    public string Plan { get; set; } = "";
    public int MonthlyCents { get; set; }
    public string PriceId { get; set; } = "";
    public bool LiveMode { get; set; }
    public bool Open { get; set; } = true;
    public string Status { get; set; } = "checkout_pending";
    public string? CheckoutSessionId { get; set; }
    public string? StripeSubscriptionId { get; set; }
    public string? StripeCustomerId { get; set; }
    public DateTimeOffset CheckoutExpiresAt { get; set; }
    public DateTimeOffset? PaidUntil { get; set; }
    public DateTimeOffset? CheckedAt { get; set; }
    public string? InviteHash { get; set; }
    public DateTimeOffset? InviteExpiresAt { get; set; }
}

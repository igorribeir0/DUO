using Duo.Domain.Common;
using Duo.Domain.Enums;
using System.Security.Cryptography;

namespace Duo.Domain.Entities;

public class CoupleInvitation : BaseEntity
{
    public Guid CoupleId { get; set; }

    public Couple Couple { get; set; } = null!;

    public Guid InvitedByUserId { get; set; }

    public Guid? AcceptedByUserId { get; private set; }

    public string? InvitedEmail { get; set; }

    public string Token { get; private set; } =
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public InvitationStatus Status { get; private set; }
        = InvitationStatus.Pending;

    public DateTime ExpiresAt { get; set; }
        = DateTime.UtcNow.AddHours(24);

    public DateTime? AcceptedAt { get; private set; }

    public bool IsValid()
    {
        return Status == InvitationStatus.Pending
            && ExpiresAt > DateTime.UtcNow;
    }

    public void Accept(Guid userId)
    {
        if (!IsValid())
            throw new InvalidOperationException(
                "Este convite nao esta mais disponivel.");

        if (userId == InvitedByUserId)
            throw new InvalidOperationException(
                "Voce nao pode aceitar seu proprio convite.");

        AcceptedByUserId = userId;
        AcceptedAt = DateTime.UtcNow;
        Status = InvitationStatus.Accepted;

        SetUpdated();
    }

    public void Cancel()
    {
        if (Status != InvitationStatus.Pending)
            throw new InvalidOperationException(
                "Somente convites pendentes podem ser cancelados.");

        Status = InvitationStatus.Cancelled;

        SetUpdated();
    }
}

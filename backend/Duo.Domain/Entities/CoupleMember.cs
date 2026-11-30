using Duo.Domain.Common;

namespace Duo.Domain.Entities;

public class CoupleMember : BaseEntity
{
    public Guid CoupleId { get; set; }

    public Couple Couple { get; set; } = null!;

    public Guid UserId { get; set; }

    public User User { get; set; } = null!;

    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LeftAt { get; set; }

    public bool IsActive { get; set; } = true;

    public bool ShareBalance { get; set; }

    public bool ShareIncome { get; set; }

    public bool ShareExpenses { get; set; }
}

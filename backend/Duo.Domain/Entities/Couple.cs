using Duo.Domain.Common;

namespace Duo.Domain.Entities;

public class Couple : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }

    public DateTime? LinkedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<CoupleMember> Members { get; set; }
        = new List<CoupleMember>();

    public ICollection<Loan> Loans { get; set; }
        = new List<Loan>();
}

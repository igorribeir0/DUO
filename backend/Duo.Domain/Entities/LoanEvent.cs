using Duo.Domain.Common;
using Duo.Domain.Enums;

namespace Duo.Domain.Entities;

public class LoanEvent : BaseEntity
{
    public Guid LoanId { get; set; }

    public Loan Loan { get; set; } = null!;

    public Guid LoanItemId { get; set; }

    public LoanItem LoanItem { get; set; } = null!;

    public Guid CreatedByUserId { get; set; }

    public LoanEventType Type { get; set; }

    public decimal Amount { get; set; }

    public string? Description { get; set; }

    public DateTime EventDate { get; set; } = DateTime.UtcNow;
}

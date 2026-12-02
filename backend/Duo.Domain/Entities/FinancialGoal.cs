using Duo.Domain.Common;

namespace Duo.Domain.Entities;

// Planning ledger only: no wallet balance, real transfer or loan is created.
public sealed class FinancialGoal : BaseEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid? PartnerUserId { get; set; }
    public Guid? CoupleId { get; set; }
    public Guid RequestId { get; set; }
    public string Title { get; set; } = "";
    public decimal Target { get; set; }
    public DateOnly? DueDate { get; set; }
    public bool Archived { get; set; }
}

public sealed class GoalContribution : BaseEntity
{
    public Guid GoalId { get; set; }
    public Guid UserId { get; set; }
    public Guid RequestId { get; set; }
    public decimal Amount { get; set; }
    public bool Withdrawal { get; set; }
}

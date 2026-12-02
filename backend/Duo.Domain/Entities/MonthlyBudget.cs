using Duo.Domain.Common;

namespace Duo.Domain.Entities;

public sealed class MonthlyBudget : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid CategoryId { get; set; }
    public string Month { get; set; } = "";
    public decimal Limit { get; set; }
}
using Duo.Domain.Common;
using Duo.Domain.Enums;

namespace Duo.Domain.Entities;

// A finite schedule: individual obligations, not cash until explicitly settled.
public sealed class ScheduledBill : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid SeriesId { get; set; }
    public int Occurrence { get; set; }
    public int OccurrenceCount { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public TransactionType Type { get; set; }
    public Guid? CategoryId { get; set; }
    public DateOnly DueDate { get; set; }
    public bool Cancelled { get; set; }
}

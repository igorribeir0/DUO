using Duo.Domain.Common;

namespace Duo.Domain.Entities;

// A request for human review, not an assertion that account data has been erased.
public sealed class SupportRequest : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid RequestId { get; set; }
    public string Kind { get; set; } = "";
    public string Message { get; set; } = "";
    public string Status { get; set; } = "open";
    public string? Reply { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}
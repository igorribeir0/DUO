using Duo.Domain.Common;
using Duo.Domain.Enums;

namespace Duo.Domain.Entities;

public class Category : BaseEntity
{
    public Guid? UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Icon { get; set; } = string.Empty;

    public string Color { get; set; } = "#173F35";

    public TransactionType Type { get; set; }

    public bool IsDefault { get; set; }

    public bool IsActive { get; set; } = true;
}

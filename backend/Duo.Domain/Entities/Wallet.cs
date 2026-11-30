using Duo.Domain.Common;
using Duo.Domain.Enums;

namespace Duo.Domain.Entities;

public class Wallet : BaseEntity
{
    public Guid UserId { get; set; }

    public User User { get; set; } = null!;

    public string Name { get; set; } = string.Empty;

    public WalletType Type { get; set; }

    public decimal InitialBalance { get; set; }

    public string Currency { get; set; } = "BRL";

    public string Color { get; set; } = "#173F35";

    public bool IsActive { get; set; } = true;

    public ICollection<Transaction> Transactions { get; set; }
        = new List<Transaction>();
}

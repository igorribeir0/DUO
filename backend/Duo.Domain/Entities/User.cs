using Duo.Domain.Common;

namespace Duo.Domain.Entities;

public class User : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string? ProfileImageUrl { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Wallet> Wallets { get; set; }
        = new List<Wallet>();
}

using System.ComponentModel.DataAnnotations;
using Duo.Domain.Enums;

namespace Duo.Api.Contracts.Finance;

public class CreateWalletRequest
{
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    public WalletType Type { get; set; }

    public decimal InitialBalance { get; set; }

    [StringLength(20)]
    public string Color { get; set; } = "#173F35";
}

public class CreateCategoryRequest
{
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    public TransactionType Type { get; set; }

    [StringLength(100)]
    public string Icon { get; set; } = "wallet";

    [StringLength(20)]
    public string Color { get; set; } = "#173F35";
}

public class CreateTransactionRequest
{
    public Guid WalletId { get; set; }

    public Guid? CategoryId { get; set; }

    [Required]
    [StringLength(250)]
    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public TransactionType Type { get; set; }

    public DateOnly? Date { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}

public record WalletResponse(
    Guid Id,
    string Name,
    WalletType Type,
    decimal InitialBalance,
    decimal Balance,
    string Currency,
    string Color,
    bool IsActive = true,
    DateTime? UpdatedAt = null
);

public class UpdateTransactionRequest : CreateTransactionRequest
{
    public DateTime? ExpectedUpdatedAt { get; set; }
}

public class CreateTransferRequest
{
    public Guid RequestId { get; set; }
    public Guid SourceWalletId { get; set; }
    public Guid DestinationWalletId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly? Date { get; set; }

    [StringLength(250)]
    public string Description { get; set; } = "Transferencia entre carteiras";

    [StringLength(1000)]
    public string? Notes { get; set; }
}

public class UpdateWalletRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
    public WalletType Type { get; set; }
    [Required, StringLength(20)]
    public string Color { get; set; } = "#173F35";
    public DateTime? ExpectedUpdatedAt { get; set; }
}

public class WalletStatusRequest
{
    public bool IsActive { get; set; }
    public DateTime? ExpectedUpdatedAt { get; set; }
}

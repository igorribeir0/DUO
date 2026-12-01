using Duo.Domain.Common;
using Duo.Domain.Enums;

namespace Duo.Domain.Entities;

public class Transaction : BaseEntity
{
    public static Transaction ForLoanPosting(Guid id) => new Transaction { Id = id };

    public Guid UserId { get; set; }

    public Guid WalletId { get; set; }

    public Wallet Wallet { get; set; } = null!;

    public Guid? CategoryId { get; set; }

    public Category? Category { get; set; }

    public Guid? CoupleId { get; set; }

    public Guid? LoanId { get; set; }

    public Guid? ScheduledBillId { get; set; }

    public Guid? TransferGroupId { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public TransactionType Type { get; set; }

    public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

    public string? Notes { get; set; }

    public bool IsShared { get; set; }

    public bool IsConfirmed { get; set; } = true;
}

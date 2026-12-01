using Duo.Domain.Common;

namespace Duo.Domain.Entities;

// Only a nickname and financial settings. Never store PAN, CVV or banking credentials.
public sealed class CreditCard : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid RequestId { get; set; }
    public string Name { get; set; } = "";
    public decimal CreditLimit { get; set; }
    public int DueDay { get; set; }
}

public sealed class CardPurchase : BaseEntity
{
    public Guid CardId { get; set; }
    public CreditCard Card { get; set; } = null!;
    public Guid RequestId { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public bool IsCancelled { get; set; }
}

public sealed class CardInstallment : BaseEntity
{
    public Guid PurchaseId { get; set; }
    public CardPurchase Purchase { get; set; } = null!;
    public int Number { get; set; }
    public DateOnly BillMonth { get; set; }
    public decimal Amount { get; set; }
}

public sealed class CardBillPayment : BaseEntity
{
    public Guid RequestId { get; set; }
    public Guid CardId { get; set; }
    public CreditCard Card { get; set; } = null!;
    public DateOnly BillMonth { get; set; }
    public Guid TransactionId { get; set; }
    public Transaction Transaction { get; set; } = null!;
    public decimal Amount { get; set; }
    public bool IsCancelled { get; set; }
}

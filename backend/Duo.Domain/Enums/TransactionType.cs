namespace Duo.Domain.Enums;

public enum TransactionType
{
    Income = 1,
    Expense = 2,
    Transfer = 3,
    LoanSent = 4,
    LoanReceived = 5,
    LoanRepaymentSent = 6,
    LoanRepaymentReceived = 7,
    TransferOut = 8,
    TransferIn = 9,
    BalanceAdjustmentOut = 10,
    BalanceAdjustmentIn = 11,
    CardBillPayment = 12
}

using Duo.Api.Contracts.Finance;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;

namespace Duo.Api.Helpers;

public static class WalletQueries
{
    public static IQueryable<WalletResponse> ForUser(
        DuoDbContext context,
        Guid userId, bool includeArchived = false)
    {
        return context.Wallets
            .Where(w =>
                w.UserId == userId &&
                (w.IsActive || includeArchived))
            .OrderBy(w => w.Name).Select(w => new WalletResponse(
                w.Id,
                w.Name,
                w.Type,
                w.InitialBalance,

                w.InitialBalance +

                w.Transactions
                    .Where(t =>
                        t.UserId == userId &&
                        t.IsConfirmed)
                    .Sum(t =>
                        t.Type == TransactionType.Income ||
                        t.Type == TransactionType.TransferIn ||
                        t.Type == TransactionType.BalanceAdjustmentIn ||
                        t.Type == TransactionType.LoanReceived ||
                        t.Type == TransactionType.LoanRepaymentReceived
                            ? t.Amount
                            : t.Type == TransactionType.Expense ||
                              t.Type == TransactionType.CardBillPayment ||
                              t.Type == TransactionType.TransferOut ||
                              t.Type == TransactionType.BalanceAdjustmentOut ||
                              t.Type == TransactionType.LoanSent ||
                              t.Type == TransactionType.LoanRepaymentSent
                                ? -t.Amount
                                : 0m),

                w.Currency,
                w.Color,
                w.IsActive,
                w.UpdatedAt
            ));
    }
}


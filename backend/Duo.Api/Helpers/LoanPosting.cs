using System.Security.Cryptography;
using System.Text;
using Duo.Domain.Enums;
using FinancialTransaction = Duo.Domain.Entities.Transaction;

namespace Duo.Api.Helpers;

public static class LoanPosting
{
    public static Guid Id(Guid user, Guid loan, Guid source, bool repayment) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"duo:loan-wallet:v1:{user:N}:{loan:N}:{source:N}:{repayment}")).AsSpan(0, 16));

    public static FinancialTransaction Create(Guid user, Guid loan, Guid source, bool repayment,
        Guid wallet, decimal amount, DateTime date, bool lender)
    {
        var entry = FinancialTransaction.ForLoanPosting(Id(user, loan, source, repayment));
        entry.UserId = user;
        entry.WalletId = wallet;
        entry.LoanId = loan;
        entry.Amount = amount;
        entry.TransactionDate = date;
        entry.IsConfirmed = true;
        entry.IsShared = false;
        entry.Type = repayment
            ? (lender ? TransactionType.LoanRepaymentReceived : TransactionType.LoanRepaymentSent)
            : (lender ? TransactionType.LoanSent : TransactionType.LoanReceived);
        entry.Description = repayment
            ? (lender ? "Devolucao recebida" : "Devolucao enviada")
            : (lender ? "Emprestimo enviado" : "Emprestimo recebido");
        return entry;
    }
}

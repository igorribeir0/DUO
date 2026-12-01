using Duo.Api.Helpers;
using Duo.Domain.Entities;
using Duo.Domain.Enums;

namespace Duo.Tests;

public class LoanPostingTests
{
    [Theory]
    [InlineData(false, true, TransactionType.LoanSent)]
    [InlineData(false, false, TransactionType.LoanReceived)]
    [InlineData(true, true, TransactionType.LoanRepaymentReceived)]
    [InlineData(true, false, TransactionType.LoanRepaymentSent)]
    public void PostingUsesCorrectDirectionAndOwner(bool repayment, bool lender, TransactionType type)
    {
        var user = Guid.NewGuid();
        var loan = Guid.NewGuid();
        var source = Guid.NewGuid();
        var wallet = Guid.NewGuid();
        var date = DateTime.UtcNow;
        var posting = LoanPosting.Create(user, loan, source, repayment, wallet, 120.50m, date, lender);
        Assert.Equal(LoanPosting.Id(user, loan, source, repayment), posting.Id);
        Assert.Equal(user, posting.UserId);
        Assert.Equal(wallet, posting.WalletId);
        Assert.Equal((Guid?)loan, posting.LoanId);
        Assert.Equal(type, posting.Type);
        Assert.Equal(120.50m, posting.Amount);
        Assert.Equal(date, posting.TransactionDate);
        Assert.True(posting.IsConfirmed);
        Assert.False(posting.IsShared);
    }

    [Fact]
    public void PostingIdIsStableAndSeparatesUserAndSource()
    {
        var user = Guid.NewGuid();
        var loan = Guid.NewGuid();
        var source = Guid.NewGuid();
        var id = LoanPosting.Id(user, loan, source, false);
        Assert.Equal(id, LoanPosting.Id(user, loan, source, false));
        Assert.NotEqual(id, LoanPosting.Id(Guid.NewGuid(), loan, source, false));
        Assert.NotEqual(id, LoanPosting.Id(user, loan, source, true));
        Assert.NotEqual(id, LoanPosting.Id(user, loan, Guid.NewGuid(), false));
    }

    [Fact]
    public void StableLoanIdIsAssignedBeforeItems()
    {
        var id = Guid.NewGuid();
        var loan = new Loan(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Teste", id: id);
        loan.AddItem("Item", 25m);
        Assert.Equal(id, loan.Id);
        Assert.Equal(id, Assert.Single(loan.Items).LoanId);
    }
}

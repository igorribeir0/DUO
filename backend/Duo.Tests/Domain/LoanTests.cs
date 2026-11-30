using Duo.Domain.Entities;
using Duo.Domain.Enums;
using Xunit;

namespace Duo.Tests.Domain;

public class LoanTests
{
    private readonly Guid _coupleId = Guid.NewGuid();
    private readonly Guid _lenderId = Guid.NewGuid();
    private readonly Guid _borrowerId = Guid.NewGuid();

    private Loan CreateLoan()
    {
        var loan = new Loan(
            _coupleId,
            _lenderId,
            _borrowerId,
            "Empréstimo de teste");

        loan.AddItem("Roupas", 100m);
        loan.AddItem("Cosméticos", 80m);
        loan.AddItem("Internet", 120m);

        loan.Confirm(_borrowerId);

        return loan;
    }

    [Fact]
    public void Loan_ShouldCalculateOriginalAmount()
    {
        var loan = CreateLoan();

        Assert.Equal(300m, loan.OriginalAmount);
        Assert.Equal(300m, loan.OutstandingAmount);
        Assert.Equal(LoanStatus.Open, loan.Status);
    }

    [Fact]
    public void Loan_ShouldRegisterPartialRepayment()
    {
        var loan = CreateLoan();
        var item = loan.Items.First();

        loan.RegisterRepayment(
            item.Id,
            50m,
            _lenderId);

        Assert.Equal(50m, loan.RepaidAmount);
        Assert.Equal(250m, loan.OutstandingAmount);
        Assert.Equal(
            LoanStatus.PartiallySettled,
            loan.Status);
    }

    [Fact]
    public void Loan_ShouldForgiveSpecificItem()
    {
        var loan = CreateLoan();

        var item = loan.Items.First(
            x => x.Description == "Cosméticos");

        loan.ForgiveAmount(
            item.Id,
            80m,
            _lenderId);

        Assert.Equal(80m, loan.ForgivenAmount);
        Assert.Equal(220m, loan.OutstandingAmount);
        Assert.True(item.IsSettled);
    }

    [Fact]
    public void Loan_ShouldCombineRepaymentAndForgiveness()
    {
        var loan = CreateLoan();

        var clothes = loan.Items.First(
            x => x.Description == "Roupas");

        var cosmetics = loan.Items.First(
            x => x.Description == "Cosméticos");

        loan.RegisterRepayment(
            clothes.Id,
            50m,
            _lenderId);

        loan.ForgiveAmount(
            cosmetics.Id,
            80m,
            _lenderId);

        Assert.Equal(300m, loan.OriginalAmount);
        Assert.Equal(50m, loan.RepaidAmount);
        Assert.Equal(80m, loan.ForgivenAmount);
        Assert.Equal(170m, loan.OutstandingAmount);
    }

    [Fact]
    public void Loan_ShouldRejectExcessiveRepayment()
    {
        var loan = CreateLoan();
        var item = loan.Items.First();

        Assert.Throws<InvalidOperationException>(() =>
            loan.RegisterRepayment(
                item.Id,
                150m,
                _lenderId));
    }

    [Fact]
    public void Loan_ShouldRejectUnauthorizedForgiveness()
    {
        var loan = CreateLoan();
        var item = loan.Items.First();

        Assert.Throws<UnauthorizedAccessException>(() =>
            loan.ForgiveAmount(
                item.Id,
                50m,
                _borrowerId));
    }

    [Fact]
    public void Loan_ShouldBeSettledWhenBalanceIsZero()
    {
        var loan = CreateLoan();

        foreach (var item in loan.Items)
        {
            loan.ForgiveAmount(
                item.Id,
                item.OutstandingAmount,
                _lenderId);
        }

        Assert.Equal(0m, loan.OutstandingAmount);
        Assert.Equal(LoanStatus.Settled, loan.Status);
    }
}
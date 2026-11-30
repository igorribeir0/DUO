using Duo.Domain.Common;
using Duo.Domain.Enums;

namespace Duo.Domain.Entities;

public class LoanItem : BaseEntity
{
    public Guid LoanId { get; private set; }

    public Loan Loan { get; private set; } = null!;

    public string Description { get; private set; }
        = string.Empty;

    public decimal Amount { get; private set; }

    private readonly List<LoanEvent> _events = new();

    public IReadOnlyCollection<LoanEvent> Events =>
        _events.AsReadOnly();

    public decimal RepaidAmount =>
        _events
            .Where(x => x.Type == LoanEventType.Repayment)
            .Sum(x => x.Amount);

    public decimal ForgivenAmount =>
        _events
            .Where(x => x.Type == LoanEventType.Forgiveness)
            .Sum(x => x.Amount);

    public decimal OutstandingAmount =>
        Amount - RepaidAmount - ForgivenAmount;

    public bool IsSettled => OutstandingAmount == 0;

    private LoanItem()
    {
    }

    public LoanItem(
        Guid loanId,
        string description,
        decimal amount)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Informe a descricao.");

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Valor invalido.");

        LoanId = loanId;
        Description = description.Trim();
        Amount = amount;
    }

    internal void RegisterEvent(
        LoanEventType type,
        decimal amount,
        Guid userId,
        string? description = null)
    {
        if (type != LoanEventType.Repayment &&
            type != LoanEventType.Forgiveness)
            throw new ArgumentException("Operacao invalida.");

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Valor invalido.");

        if (amount > OutstandingAmount)
            throw new InvalidOperationException(
                "Valor superior ao saldo pendente.");

        _events.Add(new LoanEvent
        {
            LoanId = LoanId,
            LoanItemId = Id,
            CreatedByUserId = userId,
            Type = type,
            Amount = amount,
            Description = description,
            EventDate = DateTime.UtcNow
        });

        SetUpdated();
    }
}

using Duo.Domain.Common;
using Duo.Domain.Enums;

namespace Duo.Domain.Entities;

public class Loan : BaseEntity
{
    public Guid CoupleId { get; private set; }

    public Couple Couple { get; private set; } = null!;

    public Guid LenderUserId { get; private set; }

    public User LenderUser { get; private set; } = null!;

    public Guid BorrowerUserId { get; private set; }

    public User BorrowerUser { get; private set; } = null!;

    public string Description { get; private set; }
        = string.Empty;

    public string? Notes { get; private set; }

    public DateTime LoanDate { get; private set; }
        = DateTime.UtcNow;

    public DateTime? DueDate { get; private set; }

    public LoanStatus Status { get; private set; }
        = LoanStatus.PendingConfirmation;

    private readonly List<LoanItem> _items = new();

    public IReadOnlyCollection<LoanItem> Items =>
        _items.AsReadOnly();

    public decimal OriginalAmount =>
        _items.Sum(x => x.Amount);

    public decimal RepaidAmount =>
        _items.Sum(x => x.RepaidAmount);

    public decimal ForgivenAmount =>
        _items.Sum(x => x.ForgivenAmount);

    public decimal OutstandingAmount =>
        OriginalAmount - RepaidAmount - ForgivenAmount;

    private Loan()
    {
    }

    public Loan(
        Guid coupleId,
        Guid lenderUserId,
        Guid borrowerUserId,
        string description,
        DateTime? dueDate = null,
        string? notes = null,
        Guid? id = null)
    {
        if (lenderUserId == borrowerUserId)
            throw new ArgumentException(
                "Credor e devedor devem ser diferentes.");

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException(
                "Informe a descricao do emprestimo.");

        if (id.HasValue) Id = id.Value;
        CoupleId = coupleId;
        LenderUserId = lenderUserId;
        BorrowerUserId = borrowerUserId;
        Description = description.Trim();
        DueDate = dueDate;
        Notes = notes;
    }

    public void AddItem(string description, decimal amount)
    {
        if (Status != LoanStatus.PendingConfirmation)
            throw new InvalidOperationException(
                "Emprestimo ja confirmado.");

        _items.Add(new LoanItem(
            Id,
            description,
            amount));

        SetUpdated();
    }

    public void Confirm(Guid userId)
    {
        if (userId != BorrowerUserId)
            throw new UnauthorizedAccessException(
                "Somente o devedor pode confirmar.");

        if (Status != LoanStatus.PendingConfirmation)
            throw new InvalidOperationException(
                "Emprestimo nao aguarda confirmacao.");

        if (_items.Count == 0)
            throw new InvalidOperationException(
                "Adicione pelo menos um item.");

        Status = LoanStatus.Open;

        SetUpdated();
    }

    public void RegisterRepayment(
        Guid itemId,
        decimal amount,
        Guid userId,
        string? description = null)
    {
        EnsureActive();

        if (userId != LenderUserId)
            throw new UnauthorizedAccessException(
                "Somente o credor pode confirmar recebimentos.");

        FindItem(itemId).RegisterEvent(
            LoanEventType.Repayment,
            amount,
            userId,
            description);

        UpdateStatus();
    }

    public void ForgiveAmount(
        Guid itemId,
        decimal amount,
        Guid userId,
        string? description = null)
    {
        EnsureActive();

        if (userId != LenderUserId)
            throw new UnauthorizedAccessException(
                "Somente o credor pode perdoar dividas.");

        FindItem(itemId).RegisterEvent(
            LoanEventType.Forgiveness,
            amount,
            userId,
            description);

        UpdateStatus();
    }

    public void Reject(Guid userId)
    {
        if (userId != BorrowerUserId)
            throw new UnauthorizedAccessException();

        if (Status != LoanStatus.PendingConfirmation)
            throw new InvalidOperationException();

        Status = LoanStatus.Rejected;

        SetUpdated();
    }

    public void Cancel(Guid userId)
    {
        if (userId != LenderUserId)
            throw new UnauthorizedAccessException();

        if (Status != LoanStatus.PendingConfirmation)
            throw new InvalidOperationException();

        Status = LoanStatus.Cancelled;

        SetUpdated();
    }

    private LoanItem FindItem(Guid itemId)
    {
        return _items.FirstOrDefault(x => x.Id == itemId)
            ?? throw new InvalidOperationException(
                "Item nao encontrado.");
    }

    private void EnsureActive()
    {
        if (Status != LoanStatus.Open &&
            Status != LoanStatus.PartiallySettled)
            throw new InvalidOperationException(
                "Emprestimo nao permite movimentacoes.");
    }

    private void UpdateStatus()
    {
        if (OutstandingAmount == 0)
            Status = LoanStatus.Settled;
        else if (RepaidAmount > 0 || ForgivenAmount > 0)
            Status = LoanStatus.PartiallySettled;
        else
            Status = LoanStatus.Open;

        SetUpdated();
    }
}

using System.Data;
using System.ComponentModel.DataAnnotations;
using Duo.Api.Helpers;
using Duo.Domain.Entities;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Duo.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/cards")]
[EnableRateLimiting("cards")]
public sealed class CardsController(DuoDbContext db) : ControllerBase
{
    public sealed record CardRequest(Guid RequestId, [Required, StringLength(100)] string Name, decimal CreditLimit, int DueDay);
    public sealed record PurchaseRequest(Guid RequestId, [Required, StringLength(250)] string Description,
        decimal Amount, int Installments, DateOnly PurchaseDate, DateOnly FirstBillMonth);
    public sealed record PaymentRequest(Guid RequestId, Guid WalletId, decimal ExpectedAmount);

    private IQueryable<CreditCard> Own(Guid user) => db.CreditCards.Where(c => c.UserId == user);
    private IQueryable<CardInstallment> Installments(Guid card) => db.CardInstallments
        .Where(i => i.Purchase.CardId == card && !i.Purchase.IsCancelled);
    private IQueryable<CardBillPayment> Payments(Guid card) => db.CardBillPayments.Where(p => p.CardId == card && !p.IsCancelled);
    private async Task<decimal> Outstanding(Guid card) => await Installments(card)
        .Where(i => !db.CardBillPayments.Any(p => p.CardId == card && !p.IsCancelled && p.BillMonth == i.BillMonth))
        .SumAsync(i => (decimal?)i.Amount) ?? 0m;

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var cards = await Own(user.Value).AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        var result = new List<object>();
        foreach (var card in cards)
        {
            var outstanding = await Outstanding(card.Id);
            var bills = await Installments(card.Id).AsNoTracking().GroupBy(i => i.BillMonth)
                .Select(g => new { month = g.Key, amount = g.Sum(i => i.Amount) }).OrderBy(g => g.month).ToListAsync();
            var payments = await Payments(card.Id).AsNoTracking().Select(p => new { p.Id, p.BillMonth, p.Amount }).ToListAsync();
            result.Add(new { card.Id, card.Name, card.CreditLimit, card.DueDay, outstanding,
                available = card.CreditLimit - outstanding,
                bills = bills.Select(i => new { i.month, i.amount, dueDate = CardCalendar.DueDate(i.month, card.DueDay),
                    paymentId = payments.FirstOrDefault(p => p.BillMonth == i.month)?.Id,
                    isPaid = payments.Any(p => p.BillMonth == i.month) }) });
        }
        await tx.CommitAsync();
        return Ok(result);
    }

    [HttpGet("{cardId:guid}/purchases")]
    public async Task<IActionResult> Purchases(Guid cardId)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        if (!await Own(user.Value).AnyAsync(c => c.Id == cardId)) return NotFound();
        var purchases = await db.CardPurchases.AsNoTracking().Where(p => p.CardId == cardId)
            .OrderByDescending(p => p.PurchaseDate).ThenByDescending(p => p.Id)
            .Select(p => new { p.Id, p.Description, p.Amount, p.PurchaseDate, p.IsCancelled }).ToListAsync();
        var installments = await db.CardInstallments.AsNoTracking().Where(i => i.Purchase.CardId == cardId)
            .OrderBy(i => i.Number).Select(i => new { i.PurchaseId, i.Number, i.BillMonth, i.Amount }).ToListAsync();
        var paidMonths = await Payments(cardId).Select(p => p.BillMonth).ToListAsync();
        await tx.CommitAsync();
        return Ok(purchases.Select(p => new { p.Id, p.Description, p.Amount, p.PurchaseDate, p.IsCancelled,
            installments = installments.Where(i => i.PurchaseId == p.Id).Select(i =>
                new { i.Number, i.BillMonth, i.Amount, isPaid = !p.IsCancelled && paidMonths.Contains(i.BillMonth) }) }));
    }

    [HttpPost]
    public Task<IActionResult> Create(CardRequest request) => Write(async user =>
    {
        if (request.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(request.Name) ||
            !FinanceCalendar.IsValidAmount(request.CreditLimit) || request.DueDay < 1 || request.DueDay > 31)
            return BadRequest(new { message = "Informe nome, limite e dia de vencimento validos." });
        if (await Own(user).AnyAsync(c => c.RequestId == request.RequestId))
            return Conflict(new { message = "Cartao ja registrado. Atualize os dados." });
        if (await Own(user).CountAsync() >= 20)
            return Conflict(new { message = "Limite de 20 cartoes atingido." });
        var card = new CreditCard { UserId = user, RequestId = request.RequestId, Name = request.Name.Trim(),
            CreditLimit = request.CreditLimit, DueDay = request.DueDay };
        db.CreditCards.Add(card);
        return StatusCode(201, new { card.Id });
    });

    [HttpPost("{cardId:guid}/purchases")]
    public Task<IActionResult> Purchase(Guid cardId, PurchaseRequest request) => Write(async user =>
    {
        var card = await Own(user).SingleOrDefaultAsync(c => c.Id == cardId);
        if (card == null) return NotFound();
        if (request.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(request.Description) ||
            request.PurchaseDate.Year < 1900 || request.PurchaseDate > FinanceCalendar.Today ||
            request.FirstBillMonth.Day != 1 || request.FirstBillMonth.Year < 1900 ||
            request.FirstBillMonth.Year > 2097 ||
            request.FirstBillMonth < new DateOnly(request.PurchaseDate.Year, request.PurchaseDate.Month, 1))
            return BadRequest(new { message = "Informe a compra e o mes inicial de fatura validos." });
        decimal[] amounts;
        try { amounts = CardCalendar.Split(request.Amount, request.Installments); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        if (await db.CardPurchases.AnyAsync(p => p.CardId == cardId && p.RequestId == request.RequestId))
            return Conflict(new { message = "Compra ja registrada. Atualize os dados." });
        if (await db.CardPurchases.CountAsync(p => p.CardId == cardId) >= 1000)
            return Conflict(new { message = "Limite de historico do cartao atingido." });
        if (request.Amount > card.CreditLimit - await Outstanding(cardId))
            return Conflict(new { message = "Limite disponivel insuficiente." });
        var months = Enumerable.Range(0, amounts.Length).Select(n => request.FirstBillMonth.AddMonths(n)).ToArray();
        if (await Payments(cardId).AnyAsync(p => months.Contains(p.BillMonth)))
            return Conflict(new { message = "Uma das faturas ja esta paga. Confira o mes inicial." });
        var purchase = new CardPurchase { CardId = cardId, RequestId = request.RequestId,
            Description = request.Description.Trim(), Amount = request.Amount, PurchaseDate = request.PurchaseDate };
        db.CardPurchases.Add(purchase);
        for (var n = 0; n < amounts.Length; n++)
            db.CardInstallments.Add(new CardInstallment { PurchaseId = purchase.Id, Number = n + 1,
                Amount = amounts[n], BillMonth = months[n] });
        card.SetUpdated();
        return StatusCode(201, new { purchase.Id });
    });

    [HttpPost("{cardId:guid}/purchases/{purchaseId:guid}/cancel")]
    public Task<IActionResult> CancelPurchase(Guid cardId, Guid purchaseId) => Write(async user =>
    {
        var card = await Own(user).SingleOrDefaultAsync(c => c.Id == cardId);
        if (card == null) return NotFound();
        var purchase = await db.CardPurchases.SingleOrDefaultAsync(p => p.CardId == cardId && p.Id == purchaseId);
        if (purchase == null) return NotFound();
        if (purchase.IsCancelled) return Ok(new { message = "Compra ja cancelada." });
        if (await db.CardInstallments.AnyAsync(i => i.PurchaseId == purchaseId &&
            db.CardBillPayments.Any(p => p.CardId == cardId && !p.IsCancelled && p.BillMonth == i.BillMonth)))
            return Conflict(new { message = "Compra com fatura paga. Nao cancele um pagamento real para simular reembolso." });
        purchase.IsCancelled = true;
        purchase.SetUpdated();
        card.SetUpdated();
        return Ok(new { message = "Compra cancelada." });
    });

    [HttpPost("{cardId:guid}/bills/{month}/pay")]
    public Task<IActionResult> Pay(Guid cardId, string month, PaymentRequest request) => Write(async user =>
    {
        var card = await Own(user).SingleOrDefaultAsync(c => c.Id == cardId);
        if (card == null) return NotFound();
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var billMonth) || request.RequestId == Guid.Empty)
            return BadRequest(new { message = "Fatura ou identificador invalido." });
        if (await db.CardBillPayments.AnyAsync(p => p.CardId == cardId && p.RequestId == request.RequestId) ||
            await Payments(cardId).AnyAsync(p => p.BillMonth == billMonth))
            return Conflict(new { message = "Fatura ja registrada como paga. Atualize os dados." });
        var total = await Installments(cardId).Where(i => i.BillMonth == billMonth).SumAsync(i => (decimal?)i.Amount) ?? 0m;
        if (total <= 0 || total != request.ExpectedAmount)
            return Conflict(new { message = "Valor da fatura alterado. Confira antes de pagar." });
        var wallet = await db.Wallets.SingleOrDefaultAsync(w => w.Id == request.WalletId && w.UserId == user && w.IsActive);
        if (wallet == null) return NotFound(new { message = "Carteira ativa nao encontrada." });
        if (wallet.Currency != "BRL") return BadRequest(new { message = "Selecione uma carteira em reais." });
        var entry = new Transaction { UserId = user, WalletId = wallet.Id, Description = "Fatura " + card.Name + " " + month,
            Amount = total, Type = TransactionType.CardBillPayment, TransactionDate = DateTime.UtcNow, IsConfirmed = true };
        db.Transactions.Add(entry);
        db.CardBillPayments.Add(new CardBillPayment { CardId = cardId, BillMonth = billMonth,
            RequestId = request.RequestId, TransactionId = entry.Id, Amount = total });
        card.SetUpdated();
        return Ok(new { transactionId = entry.Id });
    });

    [HttpPost("{cardId:guid}/payments/{paymentId:guid}/cancel")]
    public Task<IActionResult> CancelPayment(Guid cardId, Guid paymentId) => Write(async user =>
    {
        var card = await Own(user).SingleOrDefaultAsync(c => c.Id == cardId);
        if (card == null) return NotFound();
        var payment = await db.CardBillPayments.Include(p => p.Transaction).SingleOrDefaultAsync(p =>
            p.CardId == cardId && p.Id == paymentId && p.Transaction.UserId == user);
        if (payment == null) return NotFound();
        if (payment.IsCancelled) return Ok(new { message = "Lancamento ja estornado." });
        if (payment.Transaction.Type != TransactionType.CardBillPayment || !payment.Transaction.IsConfirmed)
            return Conflict(new { message = "Lancamento inconsistente." });
        payment.IsCancelled = true;
        payment.SetUpdated();
        payment.Transaction.IsConfirmed = false;
        payment.Transaction.SetUpdated();
        card.SetUpdated();
        return Ok(new { message = "Registro do pagamento estornado. Fatura reaberta." });
    });

    private async Task<IActionResult> Write(Func<Guid, Task<IActionResult>> operation)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var response = await operation(user.Value);
            if (response is ObjectResult obj && obj.StatusCode is >= 200 and < 300)
            {
                await db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            return response;
        }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "Dados alterados. Atualize a tela." }); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && IsConflict(pg))
        { return Conflict(new { message = "Operacao duplicada ou concorrente. Atualize os dados." }); }
        catch (PostgresException ex) when (IsConflict(ex))
        { return Conflict(new { message = "Operacao concorrente. Atualize os dados." }); }
    }
    private static bool IsConflict(PostgresException ex) => ex.SqlState is PostgresErrorCodes.UniqueViolation
        or PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;
}

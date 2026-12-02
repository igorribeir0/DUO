using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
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
[Route("api/bills")]
[EnableRateLimiting("bills")]
public sealed class BillsController(DuoDbContext db) : ControllerBase
{
    public sealed record CreateRequest(Guid RequestId, [Required, StringLength(250, MinimumLength = 2)] string Description,
        decimal Amount, TransactionType Type, Guid? CategoryId, DateOnly DueDate, int Months = 1);
    public sealed record SettleRequest(Guid WalletId, DateOnly Date, DateTime? ExpectedUpdatedAt);
    public sealed record ChangeRequest(DateTime? ExpectedUpdatedAt);
    private static bool Concurrent(Exception ex) => ex is DbUpdateConcurrencyException ||
        (ex is PostgresException p && p.SqlState is "40001" or "23505" or "40P01") ||
        (ex is DbUpdateException { InnerException: PostgresException pg } && pg.SqlState is "40001" or "23505" or "40P01");

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? month, CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        if (!FinanceCalendar.TryGetMonth(month, out var start, out var end, out var reference))
            return BadRequest(new { message = "Utilize o formato yyyy-MM." });
        var from = FinanceCalendar.FromUtc(start);
        var to = FinanceCalendar.FromUtc(end);
        var today = FinanceCalendar.Today;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var query = db.ScheduledBills.AsNoTracking().Where(x => x.UserId == id.Value);
        var rows = await query.Where(x => x.DueDate >= from && x.DueDate < to)
            .OrderBy(x => x.DueDate).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.SeriesId, x.Occurrence, x.OccurrenceCount, x.Description, x.Amount, x.Type, x.CategoryId,
                x.DueDate, x.Cancelled, x.UpdatedAt,
                settled = db.Transactions.Any(t => t.ScheduledBillId == x.Id && t.UserId == id.Value && t.IsConfirmed),
                settlement = db.Transactions.Where(t => t.ScheduledBillId == x.Id && t.UserId == id.Value && t.IsConfirmed)
                    .Select(t => new { t.Id, t.WalletId, t.TransactionDate }).FirstOrDefault()
            }).ToListAsync(ct);
        var overdue = query.Where(x => !x.Cancelled && x.DueDate < today &&
            !db.Transactions.Any(t => t.ScheduledBillId == x.Id && t.UserId == id.Value && t.IsConfirmed));
        var past = await overdue.GroupBy(x => x.Type).Select(g => new { type = g.Key, amount = g.Sum(x => x.Amount), count = g.Count() }).ToListAsync(ct);
        var pending = rows.Where(x => !x.Cancelled && !x.settled).ToArray();
        await tx.CommitAsync(ct);
        return Ok(new { month = reference, today,
            payable = pending.Where(x => x.Type == TransactionType.Expense).Sum(x => x.Amount),
            receivable = pending.Where(x => x.Type == TransactionType.Income).Sum(x => x.Amount),
            overduePayable = past.Where(x => x.type == TransactionType.Expense).Sum(x => x.amount),
            overdueReceivable = past.Where(x => x.type == TransactionType.Income).Sum(x => x.amount),
            overdueCount = past.Sum(x => x.count),
            bills = rows.Select(x => new { x.Id, x.SeriesId, x.Occurrence, x.OccurrenceCount, x.Description, x.Amount, x.Type,
                x.CategoryId, x.DueDate, x.UpdatedAt, x.settlement,
                status = BillCalendar.Status(x.Cancelled, x.settled, x.DueDate, today) }) });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateRequest request, CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        if (request.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(request.Description) ||
            request.Description.Trim().Length < 2 || !FinanceCalendar.IsValidAmount(request.Amount) ||
            request.Type is not (TransactionType.Income or TransactionType.Expense) ||
            request.Months < 1 || request.Months > 24 || request.DueDate.Year < 1900 || request.DueDate.Year > 2100 ||
            BillCalendar.OccurrenceDate(request.DueDate, request.Months - 1).Year > 2100)
            return BadRequest(new { message = "Informe descricao, valor, vencimento e repeticao validos." });
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var prior = await db.ScheduledBills.AsNoTracking().SingleOrDefaultAsync(x =>
                x.UserId == id.Value && x.SeriesId == request.RequestId && x.Occurrence == 1, ct);
            if (prior != null)
                return prior.Description == request.Description.Trim() && prior.Amount == request.Amount && prior.Type == request.Type &&
                    prior.CategoryId == request.CategoryId && prior.DueDate == request.DueDate && prior.OccurrenceCount == request.Months
                    ? Ok(new { seriesId = prior.SeriesId }) : Conflict(new { message = "Identificador ja utilizado." });
            if (await db.ScheduledBills.CountAsync(x => x.UserId == id.Value, ct) + request.Months > 2400)
                return Conflict(new { message = "Limite de registros atingido." });
            if (request.CategoryId.HasValue && !await ValidCategory(id.Value, request.CategoryId.Value, request.Type, ct))
                return BadRequest(new { message = "Categoria invalida." });
            for (var i = 0; i < request.Months; i++)
                db.ScheduledBills.Add(new ScheduledBill { UserId = id.Value, SeriesId = request.RequestId,
                    Occurrence = i + 1, OccurrenceCount = request.Months, Description = request.Description.Trim(),
                    Amount = request.Amount, Type = request.Type, CategoryId = request.CategoryId,
                    DueDate = BillCalendar.OccurrenceDate(request.DueDate, i) });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return StatusCode(201, new { seriesId = request.RequestId });
        }
        catch (Exception ex) when (Concurrent(ex))
        { return Conflict(new { message = "Operacao concorrente. Atualize antes de repetir." }); }
    }

    private Task<bool> ValidCategory(Guid id, Guid category, TransactionType type, CancellationToken ct) =>
        db.Categories.AnyAsync(c => c.Id == category && c.IsActive && c.Type == type &&
            (c.UserId == id || (c.IsDefault && c.UserId == null)), ct);

    [HttpPost("{id:guid}/settle")]
    public async Task<IActionResult> Settle(Guid id, SettleRequest request, CancellationToken ct)
    {
        if (request.Date.Year < 1900 || request.Date > FinanceCalendar.Today || request.WalletId == Guid.Empty)
            return BadRequest(new { message = "Informe carteira e data efetiva validas." });
        return await Change(id, request.ExpectedUpdatedAt, async (bill, userId, posting) =>
        {
            if (bill.Cancelled || posting != null) return Conflict(new { message = "Conta cancelada ou ja baixada." });
            var wallet = await db.Wallets.SingleOrDefaultAsync(w => w.Id == request.WalletId && w.UserId == userId && w.IsActive && w.Currency == "BRL", ct);
            if (wallet == null) return NotFound();
            // A retired category is omitted rather than attaching an invalid/foreign category.
            Guid? category = bill.CategoryId.HasValue && await ValidCategory(userId, bill.CategoryId.Value, bill.Type, ct)
                ? bill.CategoryId : null;
            var entry = new Transaction { UserId = userId, WalletId = wallet.Id, CategoryId = category,
                ScheduledBillId = bill.Id, Amount = bill.Amount, Type = bill.Type, Description = bill.Description,
                TransactionDate = FinanceCalendar.ToUtc(request.Date), IsShared = false, IsConfirmed = true };
            db.Transactions.Add(entry);
            wallet.SetUpdated();
            return Ok(new { transactionId = entry.Id });
        }, ct);
    }

    [HttpPost("{id:guid}/reverse")]
    public Task<IActionResult> Reverse(Guid id, ChangeRequest request, CancellationToken ct) =>
        Change(id, request.ExpectedUpdatedAt, async (bill, userId, posting) =>
        {
            if (bill.Cancelled || posting == null) return Conflict(new { message = "Nao existe baixa ativa." });
            var wallet = await db.Wallets.SingleOrDefaultAsync(w => w.Id == posting.WalletId && w.UserId == userId && w.IsActive, ct);
            if (wallet == null) return Conflict(new { message = "Reative a carteira da baixa antes de estornar." });
            posting.IsConfirmed = false;
            posting.SetUpdated();
            wallet.SetUpdated();
            return Ok(new { message = "Baixa estornada." });
        }, ct);

    [HttpPost("{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id, ChangeRequest request, CancellationToken ct) =>
        Change(id, request.ExpectedUpdatedAt, (bill, userId, posting) =>
        {
            if (bill.Cancelled || posting != null)
                return Task.FromResult<IActionResult>(Conflict(new { message = "Estorne a baixa antes de cancelar." }));
            bill.Cancelled = true;
            return Task.FromResult<IActionResult>(Ok(new { message = "Conta cancelada." }));
        }, ct);

    private async Task<IActionResult> Change(Guid id, DateTime? version,
        Func<ScheduledBill, Guid, Transaction?, Task<IActionResult>> action, CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var bill = await db.ScheduledBills.SingleOrDefaultAsync(x => x.Id == id && x.UserId == user.Value, ct);
            if (bill == null) return NotFound();
            if (bill.UpdatedAt != version) return Conflict(new { message = "Conta alterada. Atualize os dados." });
            var posting = await db.Transactions.SingleOrDefaultAsync(t => t.ScheduledBillId == id && t.UserId == user.Value && t.IsConfirmed, ct);
            var response = await action(bill, user.Value, posting);
            if (response is not OkObjectResult) return response;
            bill.SetUpdated();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return response;
        }
        catch (Exception ex) when (Concurrent(ex))
        { return Conflict(new { message = "Conta alterada simultaneamente. Atualize os dados." }); }
    }
}

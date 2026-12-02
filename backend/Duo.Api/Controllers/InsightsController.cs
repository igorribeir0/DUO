using System.Data;
using System.Globalization;
using Duo.Api.Helpers;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/insights")]
[EnableRateLimiting("insights")]
public sealed class InsightsController(DuoDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? month, CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        if (!FinanceCalendar.TryGetMonth(month, out var start, out var end, out var reference))
            return BadRequest(new { message = "Utilize o formato yyyy-MM." });
        var selected = DateOnly.ParseExact(reference + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var today = FinanceCalendar.Today;
        var current = new DateOnly(today.Year, today.Month, 1);
        if (selected > current)
            return BadRequest(new { message = "Selecione um mes atual ou anterior." });

        // Own confirmed operating cash entries only. No transfers, loan principal or adjustments.
        // Paid card bills are operating expenses, while card purchases do not move cash.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var id = user.Value;
        var query = db.Transactions.AsNoTracking().Where(t => t.UserId == id &&
            t.Wallet.UserId == id && t.IsConfirmed &&
            (t.Type == TransactionType.Income || t.Type == TransactionType.Expense || t.Type == TransactionType.CardBillPayment));
        var months = new List<InsightMonth>();
        foreach (var date in FinancialInsights.Months(selected))
        {
            var from = FinanceCalendar.ToUtc(date);
            var to = FinanceCalendar.ToUtc(date.AddMonths(1));
            var totals = await query.Where(t => t.TransactionDate >= from && t.TransactionDate < to)
                .GroupBy(t => t.Type).Select(g => new { type = g.Key, amount = g.Sum(t => t.Amount), count = g.Count() })
                .ToListAsync(ct);
            months.Add(new InsightMonth(date.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                totals.Where(t => t.type == TransactionType.Income).Sum(t => t.amount),
                totals.Where(t => t.type == TransactionType.Expense || t.type == TransactionType.CardBillPayment).Sum(t => t.amount),
                totals.Sum(t => t.count), date == current));
        }
        var expenseQuery = query.Where(t => (t.Type == TransactionType.Expense || t.Type == TransactionType.CardBillPayment) &&
            t.TransactionDate >= start && t.TransactionDate < end);
        var categories = await expenseQuery.GroupBy(t => new
            {
                t.CategoryId,
                Name = t.Type == TransactionType.CardBillPayment ? "Faturas de cartao" : t.Category != null &&
                    (t.Category.UserId == id || (t.Category.UserId == null && t.Category.IsDefault))
                    ? t.Category.Name : "Sem categoria"
            }).Select(g => new { name = g.Key.Name, amount = g.Sum(t => t.Amount) })
            .OrderByDescending(g => g.amount).ThenBy(g => g.name).Take(5).ToListAsync(ct);
        var focus = months[^1];
        var previous = months.Count > 1 ? months[^2] : null;
        var achievements = FinancialInsights.Achievements(months);
        await snapshot.CommitAsync(ct);
        return Ok(new
        {
            month = reference,
            currentMonth = current.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            asOf = DateTime.UtcNow,
            months,
            focus,
            previous,
            topCategories = categories.Select(c => new { c.name, c.amount,
                percentage = focus.Expenses > 0 ? Math.Round(c.amount / focus.Expenses * 100m, 2) : 0m }),
            achievements,
            basis = "cash"
        });
    }
}

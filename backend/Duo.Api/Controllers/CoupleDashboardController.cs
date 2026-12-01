using System.Data;
using Duo.Api.Helpers;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/couples/dashboard")]
public class CoupleDashboardController : ControllerBase
{
    private readonly DuoDbContext _context;

    public CoupleDashboardController(DuoDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? month = null,
        [FromQuery] Guid? coupleId = null,
        CancellationToken cancellationToken = default)
    {
        if (!FinanceCalendar.TryGetMonth(month, out var start, out var end, out var reference))
            return BadRequest(new { message = "Utilize o formato yyyy-MM." });

        // Read membership, sharing permissions and aggregates from one database snapshot.
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);

        var userId = await CurrentUser.GetActiveUserIdAsync(User, _context);
        if (userId == null)
            return Unauthorized();

        var membership = await _context.CoupleMembers.AsNoTracking()
            .Where(x => x.UserId == userId.Value && x.IsActive &&
                (!coupleId.HasValue || x.CoupleId == coupleId.Value) &&
                x.Couple.IsActive && x.Couple.LinkedAt != null)
            .Select(x => new { x.CoupleId })
            .SingleOrDefaultAsync(cancellationToken);

        if (membership == null)
            return NotFound(new { message = "Casal vinculado nao encontrado." });

        var members = await _context.CoupleMembers.AsNoTracking()
            .Where(x => x.CoupleId == membership.CoupleId && x.IsActive && x.User.IsActive)
            .Select(x => new
            {
                x.UserId,
                x.User.Name,
                x.ShareBalance,
                x.ShareIncome,
                x.ShareExpenses
            })
            .ToListAsync(cancellationToken);

        if (members.Count != 2 || !members.Any(x => x.UserId == userId.Value))
            return NotFound(new { message = "Casal vinculado nao encontrado." });

        var mine = members.Single(x => x.UserId == userId.Value);
        var partner = members.Single(x => x.UserId != userId.Value);

        var own = await ReadSummaryAsync(mine.UserId, mine.Name, true, true, true,
            start, end, cancellationToken);
        var shared = await ReadSummaryAsync(partner.UserId, partner.Name,
            partner.ShareBalance, partner.ShareIncome, partner.ShareExpenses,
            start, end, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Ok(new
        {
            month = reference,
            asOf = DateTime.UtcNow,
            own,
            partner = shared
        });
    }

    private async Task<FinancialSummary> ReadSummaryAsync(
        Guid userId, string name, bool shareBalance, bool shareIncome, bool shareExpenses,
        DateTime start, DateTime end, CancellationToken cancellationToken)
    {
        decimal? balance = null;
        decimal? income = null;
        decimal? expenses = null;

        if (shareBalance)
        {
            var wallets = await WalletQueries.ForUser(_context, userId, true)
                .AsNoTracking().ToListAsync(cancellationToken);
            balance = wallets.Sum(x => x.Balance);
        }

        var transactions = _context.Transactions.AsNoTracking()
            .Where(x => x.UserId == userId && x.IsConfirmed &&
                x.TransactionDate >= start && x.TransactionDate < end);

        if (shareIncome)
            income = await transactions.Where(x => x.Type == TransactionType.Income)
                .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;

        if (shareExpenses)
            expenses = await transactions.Where(x => x.Type == TransactionType.Expense || x.Type == TransactionType.CardBillPayment)
                .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;

        // Null is private; zero is a real, authorized amount. No derived totals that
        // could reveal a hidden metric, and no wallet/transaction details are returned.
        return new FinancialSummary(name, balance, income, expenses);
    }

    private sealed record FinancialSummary(
        string Name,
        decimal? Balance,
        decimal? Income,
        decimal? Expenses);
}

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
[Route("api/dashboard")]
public class DashboardController : ControllerBase
{
    private readonly DuoDbContext _context;

    public DashboardController(DuoDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? month = null)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        if (!FinanceCalendar.TryGetMonth(
            month,
            out var start,
            out var end,
            out var reference))
        {
            return BadRequest(new
            {
                message = "Utilize o formato yyyy-MM."
            });
        }

        var wallets = await WalletQueries
            .ForUser(_context, userId.Value, true)
            .ToListAsync();

        var transactions = _context.Transactions
            .AsNoTracking()
            .Where(x =>
                x.UserId == userId.Value &&
                x.IsConfirmed &&
                x.TransactionDate >= start &&
                x.TransactionDate < end);

        var totals = await transactions
            .GroupBy(x => x.Type)
            .Select(x => new
            {
                Type = x.Key,
                Amount = x.Sum(t => t.Amount)
            })
            .ToListAsync();

        var income = totals
            .Where(x => x.Type == TransactionType.Income)
            .Sum(x => x.Amount);

        var expenses = totals
            .Where(x => x.Type == TransactionType.Expense || x.Type == TransactionType.CardBillPayment)
            .Sum(x => x.Amount);

        var categories = await transactions
            .Where(x => x.Type == TransactionType.Expense || x.Type == TransactionType.CardBillPayment)
            .GroupBy(x => new
            {
                x.CategoryId,
                Name = x.Type == TransactionType.CardBillPayment ? "Faturas de cartao" : x.Category != null
                    ? x.Category.Name
                    : "Sem categoria"
            })
            .Select(x => new
            {
                categoryId = x.Key.CategoryId,
                name = x.Key.Name,
                amount = x.Sum(t => t.Amount)
            })
            .OrderByDescending(x => x.amount)
            .ToListAsync();

        var recentTransactions = await transactions
            .OrderByDescending(x => x.TransactionDate)
            .ThenByDescending(x => x.Id)
            .Take(10)
            .Select(x => new
            {
                x.Id,
                x.Description,
                x.Amount,
                x.Type,
                x.TransactionDate,
                walletName = x.Wallet.Name
            })
            .ToListAsync();

        return Ok(new
        {
            month = reference,
            totalBalance = wallets.Sum(x => x.Balance),
            income,
            expenses,
            monthlyResult = income - expenses,
            savingsRate = income > 0
                ? Math.Round(
                    (income - expenses) / income * 100m,
                    2)
                : 0m,
            wallets = wallets.Where(x => x.IsActive),

            expensesByCategory = categories.Select(x => new
            {
                x.categoryId,
                x.name,
                x.amount,
                percentage = expenses > 0
                    ? Math.Round(
                        x.amount / expenses * 100m,
                        2)
                    : 0m
            }),

            recentTransactions
        });
    }
}


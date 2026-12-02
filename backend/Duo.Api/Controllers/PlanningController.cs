using System.Data;
using System.Globalization;
using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Domain.Entities;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
[Route("api/planning")]
[EnableRateLimiting("membership")]
public sealed class PlanningController(DuoDbContext db) : ControllerBase
{
    public sealed record BudgetRequest(string Month, Guid CategoryId, decimal Limit, DateTime? ExpectedUpdatedAt);
    private IQueryable<Category> Categories(Guid id) => db.Categories.Where(c => c.Type == TransactionType.Expense &&
        (c.UserId == id || (c.UserId == null && c.IsDefault)));
    private IQueryable<Transaction> Expenses(Guid id, DateTime start, DateTime end) => db.Transactions.Where(t =>
        t.UserId == id && t.Wallet.UserId == id && t.IsConfirmed && t.Type == TransactionType.Expense &&
        t.TransactionDate >= start && t.TransactionDate < end);

    [HttpGet("budgets")]
    public async Task<IActionResult> Budgets([FromQuery] string? month, CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (user == null) return Unauthorized();
        if (!FinanceCalendar.TryGetMonth(month,out var start,out var end,out var reference)) return BadRequest();
        var id = user.Value;
        var rows = await (from b in db.MonthlyBudgets.AsNoTracking()
                          join c in Categories(id).AsNoTracking() on b.CategoryId equals c.Id
                          where b.UserId == id && b.Month == reference
                          orderby c.Name
                          select new { b.Id,b.CategoryId,b.Limit,b.UpdatedAt, name = c.Name,
                              spent = Expenses(id,start,end).Where(t => t.CategoryId == b.CategoryId).Sum(t => (decimal?)t.Amount) ?? 0m })
                          .ToListAsync(ct);
        var choices = await Categories(id).AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name)
            .Select(c => new { c.Id,c.Name }).Take(500).ToListAsync(ct);
        return Ok(new { month = reference, categories = choices, budgets = rows.Select(b => new
            { b.Id,b.CategoryId,b.Limit,b.UpdatedAt,b.name,b.spent, remaining = b.Limit-b.spent,
              percentage = BudgetRules.Percent(b.spent,b.Limit), status = BudgetRules.Status(b.spent,b.Limit) }) });
    }

    [HttpPut("budgets")]
    public async Task<IActionResult> Save(BudgetRequest request,CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (user == null) return Unauthorized();
        if (!FinanceCalendar.TryGetMonth(request.Month,out _,out _,out var month) || request.Month != month ||
            !FinanceCalendar.IsValidAmount(request.Limit)) return BadRequest(new { message = "Informe mes e limite valido." });
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if (!await Categories(user.Value).AnyAsync(c => c.Id == request.CategoryId && c.IsActive,ct)) return NotFound();
            var row = await db.MonthlyBudgets.SingleOrDefaultAsync(b => b.UserId == user && b.Month == month && b.CategoryId == request.CategoryId,ct);
            if (row == null)
            {
                if (request.ExpectedUpdatedAt != null) return Conflict();
                if (await db.MonthlyBudgets.CountAsync(b => b.UserId == user,ct) >= 2400) return Conflict(new { message = "Limite de orcamentos atingido." });
                row = new MonthlyBudget { UserId=user.Value, CategoryId=request.CategoryId, Month=month };
                db.MonthlyBudgets.Add(row);
            }
            else if (row.UpdatedAt != request.ExpectedUpdatedAt) return Conflict(new { message = "Orcamento alterado. Atualize." });
            row.Limit=request.Limit; row.SetUpdated();
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return NoContent();
        }
        catch(Exception ex) when(BillingAccess.Conflict(ex)) { return Conflict(new { message = "Atualize e tente novamente." }); }
    }

    [HttpDelete("budgets/{id:guid}")]
    public async Task<IActionResult> Remove(Guid id,[FromQuery] DateTime? expectedUpdatedAt,CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (user == null) return Unauthorized();
        var row = await db.MonthlyBudgets.SingleOrDefaultAsync(b => b.Id == id && b.UserId == user,ct);
        if (row == null) return NotFound();
        if (row.UpdatedAt != expectedUpdatedAt) return Conflict();
        db.MonthlyBudgets.Remove(row);
        try { await db.SaveChangesAsync(ct); } catch(DbUpdateConcurrencyException) { return Conflict(); }
        return NoContent();
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (user == null) return Unauthorized();
        var today=FinanceCalendar.Today; var horizon=today.AddDays(7);
        var id=user.Value;
        var upcoming=await db.ScheduledBills.AsNoTracking().Where(b => b.UserId==id && !b.Cancelled && b.DueDate <= horizon &&
            !db.Transactions.Any(t => t.UserId==id && t.ScheduledBillId==b.Id && t.IsConfirmed))
            .OrderBy(b => b.DueDate).ThenBy(b=>b.Id).Take(50)
            .Select(b=>new { b.Id,b.Description,b.Amount,b.DueDate,b.Type, overdue=b.DueDate<today }).ToListAsync(ct);
        FinanceCalendar.TryGetMonth(null,out var start,out var end,out var month);
        var budgets=await (from b in db.MonthlyBudgets.AsNoTracking()
                           join c in Categories(id).AsNoTracking() on b.CategoryId equals c.Id
                           where b.UserId==id && b.Month==month
                           select new { b.Id,name=c.Name,b.Limit,
                               spent=Expenses(id,start,end).Where(t=>t.CategoryId==b.CategoryId).Sum(t=>(decimal?)t.Amount)??0m })
                           .ToListAsync(ct);
        return Ok(new { today, horizon, bills=upcoming, budgets=budgets.Where(b=>b.spent>=b.Limit*0.8m)
            .Select(b=>new { b.Id,b.name,b.Limit,b.spent,status=BudgetRules.Status(b.spent,b.Limit) }) });
    }
}
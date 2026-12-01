using System.ComponentModel.DataAnnotations;
using System.Data;
using Duo.Api.Helpers;
using Duo.Domain.Entities;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Duo.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/goals")]
[EnableRateLimiting("goals")]
public sealed class GoalsController(DuoDbContext db) : ControllerBase
{
    public sealed record CreateRequest(Guid RequestId, [Required, StringLength(100, MinimumLength = 2)] string Title,
        decimal Target, DateOnly? DueDate, Guid? CoupleId);
    public sealed record ContributionRequest(Guid RequestId, decimal Amount, bool Withdrawal);
    public sealed record ArchiveRequest(bool Archived, DateTime? ExpectedUpdatedAt);

    private static bool ConflictError(Exception ex) =>
        ex is DbUpdateConcurrencyException ||
        (ex is PostgresException pg && pg.SqlState is "40001" or "23505" or "40P01") ||
        (ex is DbUpdateException { InnerException: PostgresException p } && p.SqlState is "40001" or "23505" or "40P01");

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, CancellationToken ct = default)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        if (page < 1 || page > 10000) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var query = GoalAccess.ForParticipant(db, id.Value).AsNoTracking();
        var total = await query.CountAsync(ct);
        var goals = await query.OrderBy(g => g.Archived).ThenByDescending(g => g.CreatedAt).ThenBy(g => g.Id)
            .Skip((page - 1) * 20).Take(20).ToListAsync(ct);
        var ids = goals.Select(g => g.Id).ToArray();
        var writable = (await GoalAccess.Writable(db, id.Value).Where(g => ids.Contains(g.Id)).Select(g => g.Id).ToListAsync(ct)).ToHashSet();
        var amounts = await db.GoalContributions.AsNoTracking().Where(e => ids.Contains(e.GoalId))
            .GroupBy(e => new { e.GoalId, e.UserId }).Select(g => new { g.Key.GoalId, g.Key.UserId,
                Amount = g.Sum(e => e.Withdrawal ? -e.Amount : e.Amount) }).ToListAsync(ct);
        var rows = goals.Select(g =>
        {
            var saved = amounts.Where(a => a.GoalId == g.Id).Sum(a => a.Amount);
            var own = amounts.Where(a => a.GoalId == g.Id && a.UserId == id.Value).Sum(a => a.Amount);
            return new { g.Id, g.Title, g.Target, g.DueDate, g.Archived, g.UpdatedAt, g.CreatedAt,
                shared = g.PartnerUserId != null, owner = g.OwnerUserId == id.Value,
                writable = writable.Contains(g.Id), saved, ownSaved = own,
                progress = Math.Round(saved / g.Target * 100m, 2) };
        }).ToArray();
        await tx.CommitAsync(ct);
        return Ok(new { total, page, pageSize = 20, goals = rows });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateRequest request, CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        if (request.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length < 2 ||
            !FinanceCalendar.IsValidAmount(request.Target) ||
            (request.DueDate.HasValue && (request.DueDate.Value < FinanceCalendar.Today || request.DueDate.Value.Year > 2100)))
            return BadRequest(new { message = "Informe titulo, valor e prazo validos." });
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var prior = await db.FinancialGoals.AsNoTracking().SingleOrDefaultAsync(g => g.OwnerUserId == id.Value && g.RequestId == request.RequestId, ct);
            if (prior != null)
                return prior.Title == request.Title.Trim() && prior.Target == request.Target && prior.DueDate == request.DueDate && prior.CoupleId == request.CoupleId
                    ? Ok(new { prior.Id }) : Conflict(new { message = "Identificador de operacao ja utilizado." });
            Guid? partner = null;
            if (request.CoupleId.HasValue)
            {
                var members = await db.CoupleMembers.AsNoTracking().Where(m => m.CoupleId == request.CoupleId.Value &&
                    m.IsActive && m.User.IsActive && m.Couple.IsActive && m.Couple.LinkedAt != null)
                    .Select(m => m.UserId).ToListAsync(ct);
                if (members.Count != 2 || !members.Contains(id.Value)) return NotFound();
                partner = members.Single(m => m != id.Value);
            }
            if (await db.FinancialGoals.CountAsync(g => g.OwnerUserId == id.Value, ct) >= 200)
                return Conflict(new { message = "Limite de metas atingido." });
            var goal = new FinancialGoal { OwnerUserId = id.Value, PartnerUserId = partner, CoupleId = request.CoupleId,
                RequestId = request.RequestId, Title = request.Title.Trim(), Target = request.Target, DueDate = request.DueDate };
            db.FinancialGoals.Add(goal);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return StatusCode(201, new { goal.Id });
        }
        catch (Exception ex) when (ConflictError(ex))
        { return Conflict(new { message = "Operacao concorrente. Atualize antes de tentar novamente." }); }
    }

    [HttpGet("{goalId:guid}/history")]
    public async Task<IActionResult> History(Guid goalId, CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        if (!await GoalAccess.ForParticipant(db, id.Value).AnyAsync(g => g.Id == goalId, ct)) return NotFound();
        var events = await db.GoalContributions.AsNoTracking().Where(e => e.GoalId == goalId)
            .OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
            .Select(e => new { e.Id, e.Amount, e.Withdrawal, e.CreatedAt, mine = e.UserId == id.Value })
            .ToListAsync(ct);
        return Ok(events);
    }

    [HttpPost("{goalId:guid}/contributions")]
    public async Task<IActionResult> Contribute(Guid goalId, ContributionRequest request, CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        if (request.RequestId == Guid.Empty || !FinanceCalendar.IsValidAmount(request.Amount))
            return BadRequest(new { message = "Informe um valor valido." });
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var goal = await GoalAccess.Writable(db, id.Value).SingleOrDefaultAsync(g => g.Id == goalId, ct);
            if (goal == null) return NotFound();
            var prior = await db.GoalContributions.AsNoTracking().SingleOrDefaultAsync(e =>
                e.GoalId == goalId && e.UserId == id.Value && e.RequestId == request.RequestId, ct);
            if (prior != null)
                return prior.Amount == request.Amount && prior.Withdrawal == request.Withdrawal
                    ? Ok(new { prior.Id }) : Conflict(new { message = "Identificador de operacao ja utilizado." });
            if (goal.Archived) return Conflict(new { message = "Meta arquivada." });
            var entries = db.GoalContributions.Where(e => e.GoalId == goalId);
            if (await entries.CountAsync(ct) >= 500)
                return Conflict(new { message = "Limite de registros da meta atingido." });
            var total = await entries.SumAsync(e => (decimal?)(e.Withdrawal ? -e.Amount : e.Amount), ct) ?? 0m;
            var own = await entries.Where(e => e.UserId == id.Value).SumAsync(e => (decimal?)(e.Withdrawal ? -e.Amount : e.Amount), ct) ?? 0m;
            if (!GoalAccess.ValidContribution(goal.Target, total, own, request.Amount, request.Withdrawal))
                return BadRequest(new { message = "Valor acima do restante da meta ou da sua contribuicao." });
            var entry = new GoalContribution { GoalId = goalId, UserId = id.Value, RequestId = request.RequestId,
                Amount = request.Amount, Withdrawal = request.Withdrawal };
            db.GoalContributions.Add(entry);
            goal.SetUpdated();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Ok(new { entry.Id });
        }
        catch (Exception ex) when (ConflictError(ex))
        { return Conflict(new { message = "Meta alterada simultaneamente. Atualize antes de continuar." }); }
    }

    [HttpPost("{goalId:guid}/archive")]
    public async Task<IActionResult> Archive(Guid goalId, ArchiveRequest request, CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var goal = await GoalAccess.Writable(db, id.Value).SingleOrDefaultAsync(g => g.Id == goalId && g.OwnerUserId == id.Value, ct);
            if (goal == null) return NotFound();
            if (goal.UpdatedAt != request.ExpectedUpdatedAt)
                return Conflict(new { message = "Meta alterada. Atualize os dados." });
            goal.Archived = request.Archived;
            goal.SetUpdated();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Ok(new { goal.Id, goal.Archived });
        }
        catch (Exception ex) when (ConflictError(ex))
        { return Conflict(new { message = "Meta alterada simultaneamente. Atualize os dados." }); }
    }
}

using System.Data;
using System.ComponentModel.DataAnnotations;
using Duo.Api.Helpers;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using FinancialTransaction = Duo.Domain.Entities.Transaction;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/loans")]
public class LoanWalletController(DuoDbContext db) : ControllerBase
{
    public sealed record PostingRequest(Guid WalletId, DateTime? ExpectedUpdatedAt = null);

    public sealed record CancelPostingRequest([Required, StringLength(200)] string Reason, DateTime? ExpectedUpdatedAt);


    private IQueryable<Duo.Domain.Entities.Loan> Allowed(Guid user) =>
        LoanAccess.ForParticipant(db, user);

    [HttpGet("wallet-postings")]
    public async Task<IActionResult> List([FromQuery] string scope = "all")
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        var query = Allowed(user.Value).AsNoTracking();
        if (scope == "current") query = query.Where(l => l.Couple.IsActive);
        else if (scope == "previous") query = query.Where(l => !l.Couple.IsActive);
        else if (scope != "all") return BadRequest(new { message = "Filtro de vinculo invalido." });
        var loans = await query.OrderByDescending(l => l.LoanDate)
            .ThenByDescending(l => l.Id).Take(100).Include(l => l.Items)
            .ThenInclude(i => i.Events).AsSplitQuery().ToListAsync();
        var entries = await db.Transactions.AsNoTracking()
            .Where(t => t.UserId == user.Value && t.LoanId != null &&
                (t.Type == TransactionType.LoanSent ||
                    t.Type == TransactionType.LoanReceived ||
                    t.Type == TransactionType.LoanRepaymentSent ||
                    t.Type == TransactionType.LoanRepaymentReceived))
            .Select(t => new { t.Id, t.LoanId, t.WalletId, t.UpdatedAt, t.IsConfirmed, t.Notes, walletName = t.Wallet.Name })
            .ToListAsync();
        var lookup = entries.ToDictionary(t => t.Id);
        var result = new List<object>();
        foreach (var loan in loans)
        foreach (var item in loan.Items)
        {
            void Add(Guid source, bool repayment)
            {
                var id = LoanPosting.Id(user.Value, loan.Id, source, repayment);
                if (lookup.TryGetValue(id, out var entry))
                    result.Add(new { loanId = loan.Id, sourceId = source, repayment, entry.WalletId, entry.walletName, entry.UpdatedAt, entry.IsConfirmed, entry.Notes });
            }
            Add(item.Id, false);
            foreach (var e in item.Events.Where(e => e.Type == LoanEventType.Repayment))
                Add(e.Id, true);
        }
        return Ok(result);
    }

    [HttpPost("{loanId:guid}/wallet-postings/{sourceId:guid}")]
    public async Task<IActionResult> Post(Guid loanId, Guid sourceId, PostingRequest request,
        [FromQuery] bool repayment = false)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var loan = await Allowed(user.Value).Include(l => l.Items).ThenInclude(i => i.Events)
                .SingleOrDefaultAsync(l => l.Id == loanId);
            if (loan == null) return NotFound();
            if (loan.Status != LoanStatus.Open && loan.Status != LoanStatus.PartiallySettled &&
                loan.Status != LoanStatus.Settled && !(loan.Status == LoanStatus.PendingConfirmation &&
                    loan.LenderUserId == user.Value && !repayment))
                return Conflict(new { message = "Aguarde a confirmacao do emprestimo." });

            var wallet = await db.Wallets.SingleOrDefaultAsync(w => w.Id == request.WalletId &&
                w.UserId == user.Value && w.IsActive);
            if (wallet == null) return NotFound(new { message = "Carteira ativa nao encontrada." });

            var id = LoanPosting.Id(user.Value, loanId, sourceId, repayment);
            var existing = await db.Transactions.SingleOrDefaultAsync(t => t.Id == id);
            if (existing != null && (existing.IsConfirmed || existing.UserId != user.Value || existing.LoanId != loanId))
                return Conflict(new { message = "Este valor ja foi registrado. Consulte o extrato." });

            var lender = loan.LenderUserId == user.Value;
            decimal amount;
            DateTime date;
            TransactionType type;
            if (repayment)
            {
                var e = loan.Items.SelectMany(i => i.Events)
                    .SingleOrDefault(e => e.Id == sourceId && e.Type == LoanEventType.Repayment);
                if (e == null) return NotFound();
                amount = e.Amount;
                date = e.EventDate;
                type = lender ? TransactionType.LoanRepaymentReceived : TransactionType.LoanRepaymentSent;
            }
            else
            {
                var item = loan.Items.SingleOrDefault(i => i.Id == sourceId);
                if (item == null) return NotFound();
                amount = item.Amount;
                date = loan.LoanDate;
                type = lender ? TransactionType.LoanSent : TransactionType.LoanReceived;
            }

            if (existing == null)
            {
                db.Transactions.Add(LoanPosting.Create(user.Value, loanId, sourceId, repayment,
                    wallet.Id, amount, date, lender));
            }
            else
            {
                if (existing.UpdatedAt != request.ExpectedUpdatedAt)
                    return Conflict(new { message = "Lancamento alterado. Atualize os dados." });
                if (existing.Type != type || existing.Amount != amount)
                    return Conflict(new { message = "Lancamento inconsistente." });
                var audit = (existing.Notes ?? "") + "\nReativado " + DateTime.UtcNow.ToString("O") +
                    " na carteira " + wallet.Id.ToString("N");
                if (audit.Length > 1000)
                    return Conflict(new { message = "Limite de correcoes atingido. Consulte o suporte." });
                existing.WalletId = wallet.Id;
                existing.Notes = audit;
                existing.IsConfirmed = true;
                existing.SetUpdated();
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { message = "Valor registrado na sua carteira." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            (pg.SqlState == PostgresErrorCodes.UniqueViolation || pg.SqlState == PostgresErrorCodes.SerializationFailure ||
             pg.SqlState == PostgresErrorCodes.DeadlockDetected))
        {
            return Conflict(new { message = "Registro duplicado ou concorrente. Atualize os dados." });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure ||
            ex.SqlState == PostgresErrorCodes.DeadlockDetected)
        {
            return Conflict(new { message = "Operacao concorrente. Atualize os dados." });
        }
    }

    [HttpPost("{loanId:guid}/wallet-postings/{sourceId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid loanId, Guid sourceId, CancelPostingRequest request,
        [FromQuery] bool repayment = false)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest(new { message = "Informe o motivo da correcao." });
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var id = LoanPosting.Id(user.Value, loanId, sourceId, repayment);
            var entry = await db.Transactions.SingleOrDefaultAsync(t => t.Id == id &&
                t.UserId == user.Value && t.LoanId == loanId && t.IsConfirmed);
            if (entry == null) return NotFound();
            if (entry.UpdatedAt != request.ExpectedUpdatedAt)
                return Conflict(new { message = "Lancamento alterado. Atualize os dados." });
            var audit = (entry.Notes ?? "") + "\nEstornado " + DateTime.UtcNow.ToString("O") +
                " carteira " + entry.WalletId.ToString("N") + ": " + request.Reason.Trim();
            if (audit.Length > 1000)
                return Conflict(new { message = "Limite de correcoes atingido. Consulte o suporte." });
            entry.Notes = audit;
            entry.IsConfirmed = false;
            entry.SetUpdated();
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { message = "Lancamento de caixa estornado; a divida permanece igual." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            (pg.SqlState == PostgresErrorCodes.SerializationFailure || pg.SqlState == PostgresErrorCodes.DeadlockDetected))
        {
            return Conflict(new { message = "Operacao concorrente. Atualize os dados." });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure ||
            ex.SqlState == PostgresErrorCodes.DeadlockDetected)
        {
            return Conflict(new { message = "Operacao concorrente. Atualize os dados." });
        }
    }
}

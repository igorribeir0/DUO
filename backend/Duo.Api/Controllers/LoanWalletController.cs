using System.Data;
using System.Security.Cryptography;
using System.Text;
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
    public sealed record PostingRequest(Guid WalletId);

    private static Guid PostingId(Guid user, Guid loan, Guid source, bool repayment) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"duo:loan-wallet:v1:{user:N}:{loan:N}:{source:N}:{repayment}")).AsSpan(0, 16));

    private IQueryable<Duo.Domain.Entities.Loan> Allowed(Guid user) =>
        db.Loans.Where(l => (l.LenderUserId == user || l.BorrowerUserId == user) &&
            l.Couple.IsActive && l.Couple.LinkedAt != null &&
            l.Couple.Members.Count(m => m.IsActive && m.User.IsActive) == 2 &&
            l.Couple.Members.Any(m => m.UserId == user && m.IsActive && m.User.IsActive));

    [HttpGet("wallet-postings")]
    public async Task<IActionResult> List()
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        var loans = await Allowed(user.Value).AsNoTracking().OrderByDescending(l => l.LoanDate)
            .ThenByDescending(l => l.Id).Take(100).Include(l => l.Items)
            .ThenInclude(i => i.Events).AsSplitQuery().ToListAsync();
        var entries = await db.Transactions.AsNoTracking()
            .Where(t => t.UserId == user.Value && t.LoanId != null &&
                t.IsConfirmed && (t.Type == TransactionType.LoanSent ||
                    t.Type == TransactionType.LoanReceived ||
                    t.Type == TransactionType.LoanRepaymentSent ||
                    t.Type == TransactionType.LoanRepaymentReceived))
            .Select(t => new { t.Id, t.LoanId, t.WalletId, walletName = t.Wallet.Name })
            .ToListAsync();
        var lookup = entries.ToDictionary(t => t.Id);
        var result = new List<object>();
        foreach (var loan in loans)
        foreach (var item in loan.Items)
        {
            void Add(Guid source, bool repayment)
            {
                var id = PostingId(user.Value, loan.Id, source, repayment);
                if (lookup.TryGetValue(id, out var entry))
                    result.Add(new { loanId = loan.Id, sourceId = source, repayment, entry.WalletId, entry.walletName });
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
                loan.Status != LoanStatus.Settled)
                return Conflict(new { message = "Aguarde a confirmacao do emprestimo." });

            var wallet = await db.Wallets.SingleOrDefaultAsync(w => w.Id == request.WalletId &&
                w.UserId == user.Value && w.IsActive);
            if (wallet == null) return NotFound(new { message = "Carteira ativa nao encontrada." });

            var id = PostingId(user.Value, loanId, sourceId, repayment);
            if (await db.Transactions.AnyAsync(t => t.Id == id))
                return Conflict(new { message = "Este valor ja foi registrado. Consulte o extrato." });

            var lender = loan.LenderUserId == user.Value;
            decimal amount;
            DateTime date;
            TransactionType type;
            string description;
            if (repayment)
            {
                var e = loan.Items.SelectMany(i => i.Events)
                    .SingleOrDefault(e => e.Id == sourceId && e.Type == LoanEventType.Repayment);
                if (e == null) return NotFound();
                amount = e.Amount;
                date = e.EventDate;
                type = lender ? TransactionType.LoanRepaymentReceived : TransactionType.LoanRepaymentSent;
                description = lender ? "Devolucao recebida" : "Devolucao enviada";
            }
            else
            {
                var item = loan.Items.SingleOrDefault(i => i.Id == sourceId);
                if (item == null) return NotFound();
                amount = item.Amount;
                date = loan.LoanDate;
                type = lender ? TransactionType.LoanSent : TransactionType.LoanReceived;
                description = lender ? "Emprestimo enviado" : "Emprestimo recebido";
            }

            var entry = FinancialTransaction.ForLoanPosting(id);
            entry.UserId = user.Value;
            entry.WalletId = wallet.Id;
            entry.LoanId = loan.Id;
            entry.Type = type;
            entry.Amount = amount;
            entry.Description = description;
            entry.TransactionDate = date;
            entry.IsConfirmed = true;
            entry.IsShared = false;
            db.Transactions.Add(entry);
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
}

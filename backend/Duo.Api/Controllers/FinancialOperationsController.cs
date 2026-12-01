using System.Data;
using Duo.Api.Contracts.Finance;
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
[Route("api/transactions")]
public class FinancialOperationsController : ControllerBase
{
    private readonly DuoDbContext _context;
    public FinancialOperationsController(DuoDbContext context) => _context = context;

    private IQueryable<FinancialTransaction> Editable(Guid userId) =>
        _context.Transactions.Where(x => x.UserId == userId && x.IsConfirmed &&
            (x.Type == TransactionType.Income || x.Type == TransactionType.Expense) &&
            x.TransferGroupId == null && x.CoupleId == null && x.LoanId == null && !x.IsShared);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateTransactionRequest request)
    {
        var userId = await CurrentUser.GetActiveUserIdAsync(User, _context);
        if (userId == null) return Unauthorized();

        if (!FinanceCalendar.IsValidAmount(request.Amount) ||
            string.IsNullOrWhiteSpace(request.Description) ||
            (request.Type != TransactionType.Income && request.Type != TransactionType.Expense) ||
            !ValidDate(request.Date))
            return BadRequest(new { message = "Dados da movimentacao invalidos." });

        return await Atomic(async () =>
        {
            var entry = await Editable(userId.Value).SingleOrDefaultAsync(x => x.Id == id);
            if (entry == null) return NotFound();
            if (entry.UpdatedAt != request.ExpectedUpdatedAt)
                return Conflict(new { message = "Movimentacao alterada. Atualize o extrato." });

            if (!await _context.Wallets.AnyAsync(x => x.Id == request.WalletId &&
                    x.UserId == userId.Value && x.IsActive))
                return NotFound(new { message = "Carteira nao encontrada." });

            if (request.CategoryId.HasValue &&
                !await _context.Categories.AnyAsync(x => x.Id == request.CategoryId.Value &&
                    x.IsActive && x.Type == request.Type &&
                    (x.UserId == userId.Value || (x.IsDefault && x.UserId == null))))
                return BadRequest(new { message = "Categoria invalida." });

            entry.WalletId = request.WalletId;
            entry.CategoryId = request.CategoryId;
            entry.Description = request.Description.Trim();
            entry.Amount = request.Amount;
            entry.Type = request.Type;
            entry.Notes = request.Notes;
            if (request.Date.HasValue && FinanceCalendar.FromUtc(entry.TransactionDate) != request.Date.Value)
                entry.TransactionDate = FinanceCalendar.ToUtc(request.Date.Value);
            entry.SetUpdated();

            await _context.SaveChangesAsync();
            return Ok(new { entry.Id, message = "Movimentacao atualizada." });
        });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] DateTimeOffset? expectedUpdatedAt = null)
    {
        var userId = await CurrentUser.GetActiveUserIdAsync(User, _context);
        if (userId == null) return Unauthorized();

        return await Atomic(async () =>
        {
            var entry = await Editable(userId.Value).SingleOrDefaultAsync(x => x.Id == id);
            if (entry == null) return NotFound();
            if (entry.UpdatedAt != expectedUpdatedAt?.UtcDateTime)
                return Conflict(new { message = "Movimentacao alterada. Atualize o extrato." });

            // Preserve the original row; exclude it from confirmed financial totals.
            entry.IsConfirmed = false;
            entry.SetUpdated();
            await _context.SaveChangesAsync();
            return Ok(new { message = "Movimentacao excluida." });
        });
    }

    [HttpPost("transfers")]
    public async Task<IActionResult> Transfer(CreateTransferRequest request)
    {
        var userId = await CurrentUser.GetActiveUserIdAsync(User, _context);
        if (userId == null) return Unauthorized();

        if (request.RequestId == Guid.Empty || request.SourceWalletId == request.DestinationWalletId ||
            !FinanceCalendar.IsValidAmount(request.Amount) || !ValidDate(request.Date))
            return BadRequest(new { message = "Dados da transferencia invalidos." });

        return await Atomic(async () =>
        {
            // A serializable transaction protects concurrent requests using the same group.
            // Include canceled rows, so a request ID cannot be reused after cancellation.
            if (await _context.Transactions.AnyAsync(x => x.UserId == userId.Value &&
                    x.TransferGroupId == request.RequestId))
                return Conflict(new { message = "Transferencia ja registrada. Consulte o extrato." });

            var wallets = await _context.Wallets.Where(x => x.UserId == userId.Value &&
                x.IsActive && (x.Id == request.SourceWalletId || x.Id == request.DestinationWalletId))
                .ToListAsync();

            if (wallets.Count != 2)
                return NotFound(new { message = "Carteira nao encontrada." });

            if (wallets[0].Currency != wallets[1].Currency)
                return BadRequest(new { message = "As carteiras precisam ter a mesma moeda." });

            var date = request.Date.HasValue ? FinanceCalendar.ToUtc(request.Date.Value) : DateTime.UtcNow;
            var description = string.IsNullOrWhiteSpace(request.Description)
                ? "Transferencia entre carteiras" : request.Description.Trim();

            FinancialTransaction Leg(Guid walletId, TransactionType type) => new()
            {
                UserId = userId.Value, WalletId = walletId, Type = type,
                Amount = request.Amount, TransferGroupId = request.RequestId,
                TransactionDate = date, Description = description, Notes = request.Notes,
                IsConfirmed = true, IsShared = false
            };

            _context.Transactions.AddRange(
                Leg(request.SourceWalletId, TransactionType.TransferOut),
                Leg(request.DestinationWalletId, TransactionType.TransferIn));
            await _context.SaveChangesAsync();

            return StatusCode(201, new { transferGroupId = request.RequestId, message = "Transferencia registrada." });
        });
    }

    [HttpDelete("transfers/{groupId:guid}")]
    public async Task<IActionResult> CancelTransfer(Guid groupId)
    {
        var userId = await CurrentUser.GetActiveUserIdAsync(User, _context);
        if (userId == null) return Unauthorized();

        return await Atomic(async () =>
        {
            var legs = await _context.Transactions.Where(x => x.UserId == userId.Value &&
                x.TransferGroupId == groupId && x.IsConfirmed).ToListAsync();

            if (legs.Count == 0) return NotFound();
            if (legs.Count != 2 ||
                legs.Count(x => x.Type == TransactionType.TransferOut) != 1 ||
                legs.Count(x => x.Type == TransactionType.TransferIn) != 1 ||
                legs[0].Amount != legs[1].Amount || legs[0].WalletId == legs[1].WalletId ||
                legs.Any(x => x.IsShared || x.CoupleId != null || x.LoanId != null))
                return Conflict(new { message = "Transferencia inconsistente. Nenhum valor foi alterado." });

            foreach (var leg in legs)
            {
                leg.IsConfirmed = false;
                leg.SetUpdated();
            }
            await _context.SaveChangesAsync();
            return Ok(new { message = "Transferencia cancelada nas duas carteiras." });
        });
    }

    private static bool ValidDate(DateOnly? date) =>
        !date.HasValue || (date.Value.Year >= 1900 && date.Value <= FinanceCalendar.Today);

    private async Task<IActionResult> Atomic(Func<Task<IActionResult>> operation)
    {
        try
        {
            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var result = await operation();
            await tx.CommitAsync();
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Dados alterados. Atualize antes de tentar novamente." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            IsConcurrent(pg))
        {
            return Conflict(new { message = "Operacao concorrente. Atualize o extrato." });
        }
        catch (PostgresException ex) when (IsConcurrent(ex))
        {
            return Conflict(new { message = "Operacao concorrente. Atualize o extrato." });
        }
    }

    private static bool IsConcurrent(PostgresException ex) =>
        ex.SqlState == PostgresErrorCodes.SerializationFailure ||
        ex.SqlState == PostgresErrorCodes.DeadlockDetected ||
        ex.SqlState == PostgresErrorCodes.UniqueViolation;
}

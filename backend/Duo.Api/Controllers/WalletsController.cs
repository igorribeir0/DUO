using System.Data;
using Duo.Api.Contracts.Finance;
using Npgsql;
using Duo.Api.Helpers;
using Duo.Domain.Entities;
using Duo.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/wallets")]
public class WalletsController : ControllerBase
{
    private readonly DuoDbContext _context;

    public WalletsController(DuoDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] bool includeArchived = false)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        var wallets = await WalletQueries
            .ForUser(_context, userId.Value, includeArchived)
            
            .ToListAsync();

        return Ok(wallets);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateWalletRequest request)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        if (!Enum.IsDefined(request.Type))
            return BadRequest(new
            {
                message = "Tipo de carteira invalido."
            });

        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new
            {
                message = "Informe o nome da carteira."
            });

        if (request.InitialBalance > 999999999.99m ||
            request.InitialBalance < -999999999.99m ||
            decimal.Round(request.InitialBalance, 2)
                != request.InitialBalance)
        {
            return BadRequest(new
            {
                message = "Saldo inicial invalido."
            });
        }

        var wallet = new Wallet
        {
            UserId = userId.Value,
            Name = request.Name.Trim(),
            Type = request.Type,
            InitialBalance = request.InitialBalance,
            Currency = "BRL",
            Color = request.Color,
            IsActive = true
        };

        _context.Wallets.Add(wallet);

        await _context.SaveChangesAsync();

        return StatusCode(201, new WalletResponse(
            wallet.Id,
            wallet.Name,
            wallet.Type,
            wallet.InitialBalance,
            wallet.InitialBalance,
            wallet.Currency,
            wallet.Color));
    }

    [HttpPut("{id:guid}")]
    public Task<IActionResult> Update(Guid id, UpdateWalletRequest request)
    {
        if (!Enum.IsDefined(request.Type) || string.IsNullOrWhiteSpace(request.Name) ||
            !System.Text.RegularExpressions.Regex.IsMatch(request.Color ?? "", "^#[0-9a-fA-F]{6}$"))
            return Task.FromResult<IActionResult>(BadRequest(new { message = "Dados da carteira invalidos." }));

        return ChangeAsync(id, request.ExpectedUpdatedAt, async (wallet, userId) =>
        {
            wallet.Name = request.Name.Trim();
            wallet.Type = request.Type;
            wallet.Color = request.Color;
            return await Task.FromResult<IActionResult>(Ok(new { message = "Carteira atualizada." }));
        });
    }

    [HttpPut("{id:guid}/status")]
    public Task<IActionResult> ChangeStatus(Guid id, WalletStatusRequest request) =>
        ChangeAsync(id, request.ExpectedUpdatedAt, async (wallet, userId) =>
        {
            if (!request.IsActive)
            {
                var current = await WalletQueries.ForUser(_context, userId, true)
                    .SingleAsync(x => x.Id == id);
                if (current.Balance != 0m)
                    return Conflict(new { message = "Zere o saldo antes de arquivar a carteira." });
            }

            wallet.IsActive = request.IsActive;
            return Ok(new { message = request.IsActive ? "Carteira reativada." : "Carteira arquivada." });
        });

    public sealed record AdjustmentRequest(decimal ExpectedBalance, decimal ActualBalance,
        DateTime? ExpectedUpdatedAt, [Required, StringLength(250)] string Reason);

    [HttpPost("{id:guid}/adjustments")]
    public Task<IActionResult> Adjust(Guid id, AdjustmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) ||
            Math.Abs(request.ActualBalance) > 999999999.99m ||
            decimal.Round(request.ActualBalance, 2) != request.ActualBalance)
            return Task.FromResult<IActionResult>(BadRequest(new { message = "Informe saldo e motivo validos." }));

        return ChangeAsync(id, request.ExpectedUpdatedAt, async (wallet, userId) =>
        {
            if (!wallet.IsActive) return Conflict(new { message = "Reative a carteira antes de ajustar." });
            var current = await WalletQueries.ForUser(_context, userId, true).SingleAsync(x => x.Id == id);
            if (current.Balance != request.ExpectedBalance)
                return Conflict(new { message = "Saldo alterado. Atualize antes de ajustar." });
            var difference = request.ActualBalance - current.Balance;
            if (difference == 0m)
                return Ok(new { message = "Saldo ja reconciliado." });
            if (Math.Abs(difference) > 999999999.99m)
                return BadRequest(new { message = "Diferenca excede o limite permitido." });
            _context.Transactions.Add(new Transaction
            {
                UserId = userId, WalletId = wallet.Id, Amount = Math.Abs(difference),
                Type = difference > 0 ? TransactionType.BalanceAdjustmentIn : TransactionType.BalanceAdjustmentOut,
                Description = "Ajuste de saldo", Notes = request.Reason.Trim(),
                TransactionDate = DateTime.UtcNow, IsConfirmed = true, IsShared = false
            });
            return Ok(new { message = "Saldo ajustado com historico." });
        });
    }

    private async Task<IActionResult> ChangeAsync(
        Guid id, DateTime? expectedUpdatedAt,
        Func<Wallet, Guid, Task<IActionResult>> change)
    {
        var userId = await CurrentUser.GetActiveUserIdAsync(User, _context);
        if (userId == null) return Unauthorized();

        try
        {
            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var wallet = await _context.Wallets.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId.Value);
            if (wallet == null) return NotFound();
            if (wallet.UpdatedAt != expectedUpdatedAt)
                return Conflict(new { message = "Carteira alterada. Atualize os dados." });
            var result = await change(wallet, userId.Value);
            if (result is not OkObjectResult) return result;
            wallet.SetUpdated();
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Carteira alterada. Atualize os dados." });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure || ex.SqlState == PostgresErrorCodes.DeadlockDetected)
        {
            return Conflict(new { message = "Operacao concorrente. Atualize os dados." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            (pg.SqlState == PostgresErrorCodes.SerializationFailure || pg.SqlState == PostgresErrorCodes.DeadlockDetected))
        {
            return Conflict(new { message = "Operacao concorrente. Atualize os dados." });
        }
    }
}

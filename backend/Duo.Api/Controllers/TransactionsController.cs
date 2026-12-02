using Duo.Api.Contracts.Finance;
using Duo.Api.Helpers;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using FinancialTransaction = Duo.Domain.Entities.Transaction;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/transactions")]
public class TransactionsController : ControllerBase
{
    private readonly DuoDbContext _context;

    public TransactionsController(DuoDbContext context)
    {
        _context = context;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateTransactionRequest request)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        if (!FinanceCalendar.IsValidAmount(request.Amount))
            return BadRequest(new
            {
                message = "Informe um valor monetario valido."
            });

        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new
            {
                message = "Informe a descricao."
            });

        if (request.Type != TransactionType.Income &&
            request.Type != TransactionType.Expense)
        {
            return BadRequest(new
            {
                message = "Informe receita ou despesa."
            });
        }

        var wallet = await _context.Wallets
            .FirstOrDefaultAsync(x =>
                x.Id == request.WalletId &&
                x.UserId == userId.Value &&
                x.IsActive);

        if (wallet == null)
            return NotFound(new
            {
                message = "Carteira nao encontrada."
            });

        if (request.CategoryId.HasValue)
        {
            var validCategory = await _context.Categories
                .AnyAsync(x =>
                    x.Id == request.CategoryId.Value &&
                    x.IsActive &&
                    x.Type == request.Type &&
                    (x.UserId == userId.Value ||
                    (x.IsDefault && x.UserId == null)));

            if (!validCategory)
                return BadRequest(new
                {
                    message = "Categoria invalida."
                });
        }

        if (request.Date.HasValue &&
            (request.Date.Value.Year < 1900 ||
             request.Date.Value > FinanceCalendar.Today))
        {
            return BadRequest(new
            {
                message = "Data da movimentacao invalida."
            });
        }

        var transaction = new FinancialTransaction
        {
            UserId = userId.Value,
            WalletId = wallet.Id,
            CategoryId = request.CategoryId,
            Description = request.Description.Trim(),
            Amount = request.Amount,
            Type = request.Type,
            TransactionDate = request.Date.HasValue
                ? FinanceCalendar.ToUtc(request.Date.Value)
                : DateTime.UtcNow,
            Notes = request.Notes,
            IsShared = false,
            IsConfirmed = true
        };

        _context.Transactions.Add(transaction);

        await _context.SaveChangesAsync();

        return StatusCode(201, new
        {
            transaction.Id,
            transaction.WalletId,
            transaction.CategoryId,
            transaction.Description,
            transaction.Amount,
            transaction.Type,
            transaction.TransactionDate
        });
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? month = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] Guid? walletId = null)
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

        if (page < 1 || page > 100000 ||
            pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                message = "Paginacao invalida."
            });
        }

        var query = _context.Transactions
            .AsNoTracking()
            .Where(x =>
                x.UserId == userId.Value &&
                x.IsConfirmed &&
                x.TransactionDate >= start &&
                x.TransactionDate < end);

        if (walletId.HasValue)
        {
            if (!await _context.Wallets.AnyAsync(x => x.Id == walletId.Value && x.UserId == userId.Value))
                return NotFound();
            query = query.Where(x => x.WalletId == walletId.Value);
        }

        var total = await query.CountAsync();

        var transactions = await query
            .OrderByDescending(x => x.TransactionDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.WalletId,
                walletName = x.Wallet.Name,
                x.CategoryId,
                categoryName = x.Type == TransactionType.CardBillPayment ? "Faturas de cartao" : x.Category != null
                    ? x.Category.Name
                    : "Sem categoria",
                x.Description,
                x.Amount,
                x.Type,
                x.TransactionDate,
                x.Notes,
                x.TransferGroupId,
                x.UpdatedAt,
                canEdit = (x.Type == TransactionType.Income || x.Type == TransactionType.Expense) &&
                    x.TransferGroupId == null && x.CoupleId == null && x.LoanId == null && x.ScheduledBillId == null && !x.IsShared
            })
            .ToListAsync();

        return Ok(new
        {
            month = reference,
            page,
            pageSize,
            total,
            transactions = transactions.Select(x => new
            {
                x.Id, x.WalletId, x.walletName, x.CategoryId, x.categoryName,
                x.Description, x.Amount, x.Type, x.TransactionDate, x.Notes,
                x.TransferGroupId, x.UpdatedAt, x.canEdit,
                date = FinanceCalendar.FromUtc(x.TransactionDate)
            })
        });
    }
}

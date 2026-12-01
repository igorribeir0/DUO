using System.Data;
using System.Security.Cryptography;
using System.Text;
using Duo.Api.Contracts.Loans;
using Npgsql;
using Duo.Api.Helpers;
using Duo.Domain.Entities;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/loans")]
public class LoansController : ControllerBase
{
    private readonly DuoDbContext _context;

    public LoansController(DuoDbContext context)
    {
        _context = context;
    }

    private async Task<Guid?> GetLinkedCoupleAsync(Guid userId)
    {
        return await _context.CoupleMembers
            .Where(x =>
                x.UserId == userId &&
                x.IsActive &&
                x.Couple.IsActive &&
                x.Couple.LinkedAt != null &&
                x.Couple.Members.Count(m =>
                    m.IsActive && m.User.IsActive) == 2)
            .Select(x => (Guid?)x.CoupleId)
            .SingleOrDefaultAsync();
    }

    private IQueryable<Loan> AuthorizedLoans(
        Guid coupleId,
        Guid userId)
    {
        return _context.Loans
            .Where(x =>
                x.CoupleId == coupleId &&
                (x.LenderUserId == userId ||
                 x.BorrowerUserId == userId))
            .Include(x => x.Items)
            .ThenInclude(x => x.Events);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateLoanRequest request)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        return await Atomic(async () =>
        {
        var coupleId = await GetLinkedCoupleAsync(
            userId.Value);

        if (coupleId == null)
            return Conflict(new
            {
                message = "Voce precisa possuir um casal vinculado."
            });

        var partnerId = await _context.CoupleMembers
            .Where(x =>
                x.CoupleId == coupleId.Value &&
                x.UserId != userId.Value &&
                x.IsActive &&
                x.User.IsActive)
            .Select(x => (Guid?)x.UserId)
            .SingleOrDefaultAsync();

        if (partnerId == null)
            return Conflict(new
            {
                message = "Parceiro indisponivel."
            });

        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new
            {
                message = "Informe a descricao."
            });

        if (request.Items == null ||
            request.Items.Count == 0 ||
            request.Items.Count > 50)
        {
            return BadRequest(new
            {
                message = "Informe entre 1 e 50 itens."
            });
        }

        foreach (var item in request.Items)
        {
            if (item == null ||
                string.IsNullOrWhiteSpace(item.Description) ||
                !FinanceCalendar.IsValidAmount(item.Amount))
            {
                return BadRequest(new
                {
                    message = "Existe um item invalido."
                });
            }
        }

        if (request.DueDate.HasValue &&
            (request.DueDate.Value.Year < 1900 ||
             request.DueDate.Value.Year > 2100))
        {
            return BadRequest(new
            {
                message = "Data de vencimento invalida."
            });
        }

        DateTime? dueDate = request.DueDate.HasValue
            ? FinanceCalendar.ToUtc(request.DueDate.Value)
            : null;

        if (request.SourceWalletId.HasValue &&
            !await _context.Wallets.AnyAsync(w => w.Id == request.SourceWalletId.Value &&
                w.UserId == userId.Value && w.IsActive))
            return NotFound(new { message = "Carteira de origem nao encontrada." });

        if (request.RequestId == Guid.Empty)
            return BadRequest(new { message = "Identificador da operacao invalido." });
        Guid? stableId = request.RequestId.HasValue
            ? new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"duo:loan-create:v1:{userId.Value:N}:{request.RequestId.Value:N}")).AsSpan(0, 16))
            : null;
        if (stableId.HasValue && await _context.Loans.AnyAsync(l => l.Id == stableId.Value))
            return Conflict(new { message = "Emprestimo ja registrado. Consulte a lista antes de iniciar outro." });

        var loan = new Loan(
            coupleId.Value,
            userId.Value,
            partnerId.Value,
            request.Description.Trim(),
            dueDate,
            request.Notes,
            stableId);

        foreach (var item in request.Items)
        {
            loan.AddItem(
                item.Description.Trim(),
                item.Amount);
        }

        _context.Loans.Add(loan);
        if (request.SourceWalletId.HasValue)
        {
            foreach (var item in loan.Items)
                _context.Transactions.Add(LoanPosting.Create(userId.Value, loan.Id, item.Id, false,
                    request.SourceWalletId.Value, item.Amount, loan.LoanDate, true));
        }

        await _context.SaveChangesAsync();

        return StatusCode(201,
            ToResponse(loan, userId.Value));
        });
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        if (page < 1 || page > 100000 ||
            pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                message = "Paginacao invalida."
            });
        }

        var coupleId = await GetLinkedCoupleAsync(
            userId.Value);

        if (coupleId == null)
        {
            return Ok(new
            {
                page,
                pageSize,
                total = 0,
                loans = Array.Empty<object>()
            });
        }

        var query = AuthorizedLoans(
            coupleId.Value,
            userId.Value)
            .AsNoTracking();

        var total = await query.CountAsync();

        var loans = await query
            .OrderByDescending(x => x.LoanDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .AsSplitQuery()
            .ToListAsync();

        return Ok(new
        {
            page,
            pageSize,
            total,
            loans = loans.Select(x =>
                ToResponse(x, userId.Value))
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        var coupleId = await GetLinkedCoupleAsync(
            userId.Value);

        if (coupleId == null)
            return NotFound();

        var loan = await AuthorizedLoans(
            coupleId.Value,
            userId.Value)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (loan == null)
            return NotFound();

        return Ok(ToResponse(loan, userId.Value));
    }

    public sealed record ConfirmLoanRequest(Guid? WalletId = null);

    [HttpPost("{id:guid}/confirm")]
    public Task<IActionResult> Confirm(Guid id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ConfirmLoanRequest? request = null)
    {
        return ModifyCashAsync(id, async (loan, userId) =>
        {
            loan.Confirm(userId);
            if (request?.WalletId is Guid walletId)
            {
                if (!await _context.Wallets.AnyAsync(w => w.Id == walletId &&
                    w.UserId == userId && w.IsActive))
                    throw new ArgumentException("Carteira de recebimento invalida.");
                foreach (var item in loan.Items)
                    _context.Transactions.Add(LoanPosting.Create(userId, loan.Id, item.Id, false,
                        walletId, item.Amount, loan.LoanDate, false));
            }
        });
    }

    [HttpPost("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id)
    {
        return ModifyAsync(id,
            (loan, userId) => loan.Reject(userId));
    }

    [HttpPost("{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id)
    {
        return ModifyAsync(id,
            (loan, userId) => loan.Cancel(userId));
    }

    [HttpPost("{id:guid}/items/{itemId:guid}/repayment")]
    public Task<IActionResult> Repayment(
        Guid id,
        Guid itemId,
        LoanEventRequest request)
    {
        return RegisterEventAsync(
            id,
            itemId,
            request,
            false);
    }

    [HttpPost("{id:guid}/items/{itemId:guid}/forgive")]
    public Task<IActionResult> Forgive(
        Guid id,
        Guid itemId,
        LoanEventRequest request)
    {
        return RegisterEventAsync(
            id,
            itemId,
            request,
            true);
    }

    private async Task<IActionResult> RegisterEventAsync(
        Guid id,
        Guid itemId,
        LoanEventRequest request,
        bool forgive)
    {
        if (!FinanceCalendar.IsValidAmount(request.Amount))
        {
            return BadRequest(new
            {
                message = "Valor monetario invalido."
            });
        }

        return await ModifyCashAsync(id, async (loan, userId) =>
        {
            var item = loan.Items
                .FirstOrDefault(x => x.Id == itemId)
                ?? throw new InvalidOperationException(
                    "Item nao encontrado.");

            if (request.ExpectedUpdatedAt.HasValue && loan.UpdatedAt != request.ExpectedUpdatedAt)
                throw new InvalidOperationException("Emprestimo alterado. Consulte novamente.");
            if (forgive && request.WalletId.HasValue)
                throw new ArgumentException("Perdao nao movimenta carteira.");
            if (request.WalletId.HasValue && !request.ExpectedUpdatedAt.HasValue)
                throw new ArgumentException("Atualize a versao do emprestimo.");
            if (request.WalletId.HasValue && !await _context.Wallets.AnyAsync(w =>
                w.Id == request.WalletId.Value && w.UserId == userId && w.IsActive))
                throw new ArgumentException("Carteira de recebimento invalida.");

            var existingEvents = item.Events
                .Select(x => x.Id)
                .ToHashSet();

            if (forgive)
            {
                loan.ForgiveAmount(
                    itemId,
                    request.Amount,
                    userId,
                    request.Description);
            }
            else
            {
                loan.RegisterRepayment(
                    itemId,
                    request.Amount,
                    userId,
                    request.Description);
            }

            var newEvent = item.Events
                .Single(x => !existingEvents.Contains(x.Id));

            _context.LoanEvents.Add(newEvent);
            if (request.WalletId.HasValue)
                _context.Transactions.Add(LoanPosting.Create(userId, loan.Id, newEvent.Id, true,
                    request.WalletId.Value, newEvent.Amount, newEvent.EventDate, true));
        });
    }

    private Task<IActionResult> ModifyAsync(
        Guid id,
        Action<Loan, Guid> operation) => ModifyCashAsync(id, (loan, user) =>
        {
            operation(loan, user);
            return Task.CompletedTask;
        });

    private async Task<IActionResult> ModifyCashAsync(Guid id, Func<Loan, Guid, Task> operation)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        return await Atomic(async () =>
        {
        var coupleId = await GetLinkedCoupleAsync(
            userId.Value);

        if (coupleId == null)
            return NotFound();

        var loan = await AuthorizedLoans(
            coupleId.Value,
            userId.Value)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (loan == null)
            return NotFound(new
            {
                message = "Emprestimo nao encontrado."
            });

        try
        {
            await operation(loan, userId.Value);

            await _context.SaveChangesAsync();

            return Ok(ToResponse(
                loan,
                userId.Value));
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(403, new
            {
                message = "Voce nao possui permissao para esta operacao."
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new
            {
                message = ex.Message
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new
            {
                message = "O emprestimo foi alterado. Consulte novamente."
            });
        }
        });
    }

    private async Task<IActionResult> Atomic(Func<Task<IActionResult>> operation)
    {
        try
        {
            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var result = await operation();
            if (result is OkObjectResult || result is ObjectResult { StatusCode: 201 })
                await tx.CommitAsync();
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Dados alterados. Consulte novamente." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && Concurrent(pg))
        {
            return Conflict(new { message = "Operacao concorrente. Consulte novamente." });
        }
        catch (PostgresException ex) when (Concurrent(ex))
        {
            return Conflict(new { message = "Operacao concorrente. Consulte novamente." });
        }
    }

    private static bool Concurrent(PostgresException ex) => ex.SqlState == PostgresErrorCodes.SerializationFailure ||
        ex.SqlState == PostgresErrorCodes.DeadlockDetected || ex.SqlState == PostgresErrorCodes.UniqueViolation;

    private static object ToResponse(
        Loan loan,
        Guid userId)
    {
        return new
        {
            loan.Id,
            loan.CoupleId,
            loan.LenderUserId,
            loan.BorrowerUserId,
            loan.Description,
            loan.Notes,
            loan.LoanDate,
            loan.DueDate,
            loan.UpdatedAt,

            status = loan.Status.ToString(),

            isLender = loan.LenderUserId == userId,

            loan.OriginalAmount,
            loan.RepaidAmount,
            loan.ForgivenAmount,
            loan.OutstandingAmount,

            items = loan.Items.Select(item => new
            {
                item.Id,
                item.Description,
                item.Amount,
                item.RepaidAmount,
                item.ForgivenAmount,
                item.OutstandingAmount,
                item.IsSettled,

                events = item.Events
                    .OrderByDescending(e => e.EventDate)
                    .ThenByDescending(e => e.Id)
                    .Select(e => new
                    {
                        e.Id,
                        type = e.Type.ToString(),
                        e.Amount,
                        e.Description,
                        e.EventDate,
                        e.CreatedByUserId
                    })
            })
        };
    }
}

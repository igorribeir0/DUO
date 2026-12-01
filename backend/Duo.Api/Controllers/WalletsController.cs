using Duo.Api.Contracts.Finance;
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
[Route("api/wallets")]
public class WalletsController : ControllerBase
{
    private readonly DuoDbContext _context;

    public WalletsController(DuoDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        var wallets = await WalletQueries
            .ForUser(_context, userId.Value)
            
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
}



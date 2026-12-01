using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Duo.Api.Contracts.Auth;
using Duo.Api.Services;
using Duo.Infrastructure.Identity;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

using DomainUser = Duo.Domain.Entities.User;

namespace Duo.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly DuoDbContext _context;
    private readonly JwtTokenService _jwtService;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        DuoDbContext context,
        JwtTokenService jwtService)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _jwtService = jwtService;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        [FromServices] IConfiguration configuration,
        [FromServices] IWebHostEnvironment environment)
    {
        // Pilot access: allow local provisioning, but disable public self-registration by default.
        if (!configuration.GetValue("Duo:AllowRegistration", environment.IsDevelopment()))
        {
            return StatusCode(403, new { message = "Cadastro fechado durante o piloto." });
        }
        var email = request.Email.Trim();
        var name = request.Name.Trim();

        if (name.Length < 2)
        {
            return BadRequest(new
            {
                message = "Informe um nome valido."
            });
        }

        var existingUser = await _userManager
            .FindByEmailAsync(email);

        if (existingUser != null)
        {
            return Conflict(new
            {
                message = "Nao foi possivel criar esta conta."
            });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var domainUser = new DomainUser
        {
            Name = name,
            IsActive = true
        };

        _context.DomainUsers.Add(domainUser);

        await _context.SaveChangesAsync();

        var applicationUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            DomainUserId = domainUser.Id,
            UserName = email,
            Email = email,
            EmailConfirmed = false,
            LockoutEnabled = true
        };

        var result = await _userManager.CreateAsync(
            applicationUser,
            request.Password);

        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();

            return BadRequest(new
            {
                message = "Nao foi possivel criar a conta.",
                errors = result.Errors
                    .Select(x => x.Description)
                    .ToArray()
            });
        }

        await transaction.CommitAsync();

        return StatusCode(201, new
        {
            message = "Conta criada com sucesso.",
            userId = domainUser.Id,
            name = domainUser.Name,
            email = applicationUser.Email
        });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(
        LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(
            request.Email.Trim());

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Email ou senha invalidos."
            });
        }

        var result = await _signInManager
            .CheckPasswordSignInAsync(
                user,
                request.Password,
                lockoutOnFailure: true);

        if (!result.Succeeded || user.TwoFactorEnabled)
        {
            return Unauthorized(new
            {
                message = "Nao foi possivel autenticar."
            });
        }

        var domainUser = await _context.DomainUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == user.DomainUserId &&
                x.IsActive);

        if (domainUser == null)
        {
            return Unauthorized(new
            {
                message = "Usuario indisponivel."
            });
        }

        var response = _jwtService.GenerateToken(
            user,
            domainUser.Name);

        return Ok(response);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var userIdClaim = User.FindFirstValue(
            JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var user = await _context.Users
            .AsNoTracking()
            .Where(x =>
                x.DomainUserId == userId &&
                x.DomainUser.IsActive)
            .Select(x => new
            {
                userId = x.DomainUserId,
                name = x.DomainUser.Name,
                email = x.Email,
                profileImageUrl = x.DomainUser.ProfileImageUrl,
                createdAt = x.DomainUser.CreatedAt
            })
            .FirstOrDefaultAsync();

        if (user == null)
        {
            return Unauthorized();
        }

        return Ok(user);
    }
}

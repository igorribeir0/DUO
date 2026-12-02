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
using Npgsql;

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
    private readonly AccountEmail _email;
    private readonly AccountMailThrottle _throttle;
    private readonly ILogger<AuthController> _log;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        DuoDbContext context,
        JwtTokenService jwtService, AccountEmail email, AccountMailThrottle throttle, ILogger<AuthController> log)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _jwtService = jwtService;
        _email = email;
        _throttle = throttle;
        _log = log;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        [FromServices] IWebHostEnvironment environment)
    {
        // Never expose unverified self-registration in production.
        if (!_email.RegistrationAllowed(environment, request.Email))
        {
            return StatusCode(403, new { message = "Cadastro temporariamente indisponivel." });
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
            if (_email.RequiresVerification)
            {
                var active = await FindActiveAsync(email);
                await TrySendVerificationAsync(active);
                return Accepted(new { message = "Se o endereco puder ser cadastrado, siga as instrucoes no e-mail.", requiresVerification = true });
            }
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

        IdentityResult result;
        try
        {
            result = await _userManager.CreateAsync(applicationUser, request.Password);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync();
            return _email.RequiresVerification
                ? Accepted(new { message = "Se o endereco puder ser cadastrado, siga as instrucoes no e-mail.", requiresVerification = true })
                : Conflict(new { message = "Nao foi possivel criar esta conta." });
        }

        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            if (_email.RequiresVerification && result.Errors.Any(e => e.Code == "DuplicateEmail" || e.Code == "DuplicateUserName"))
                return Accepted(new { message = "Se o endereco puder ser cadastrado, siga as instrucoes no e-mail.", requiresVerification = true });

            return BadRequest(new
            {
                message = "Nao foi possivel criar a conta.",
                errors = result.Errors
                    .Select(x => x.Description)
                    .ToArray()
            });
        }

        await transaction.CommitAsync();
        if (_email.RequiresVerification)
        {
            await TrySendVerificationAsync(applicationUser);
            return Accepted(new { message = "Se o endereco puder ser cadastrado, siga as instrucoes no e-mail.", requiresVerification = true });
        }

        return StatusCode(201, new
        {
            message = "Conta criada com sucesso.",
            userId = domainUser.Id,
            name = domainUser.Name,
            email = applicationUser.Email,
            requiresVerification = false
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

        if (_email.RequiresVerification && !user.EmailConfirmed)
            return StatusCode(403, new { message = "Confirme seu e-mail para entrar.", code = "EMAIL_NOT_VERIFIED" });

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
                emailConfirmed = x.EmailConfirmed,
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

    [HttpGet("options")]
    [AllowAnonymous]
    public IActionResult Options([FromServices] IWebHostEnvironment environment) =>
        Ok(new { registrationAllowed = _email.RegistrationAllowed(environment),
            emailEnabled = _email.Ready, requiresVerification = _email.RequiresVerification });

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [EnableRateLimiting("email")]
    public async Task<IActionResult> Resend(EmailActionRequest request)
    {
        if (!_email.Ready) return StatusCode(503, new { message = "Envio de e-mail indisponivel." });
        var user = await FindActiveAsync(request.Email);
        await TrySendVerificationAsync(user);
        return Accepted(new { message = "Se o endereco for elegivel, enviaremos as instrucoes." });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("email")]
    public async Task<IActionResult> Forgot(EmailActionRequest request)
    {
        if (!_email.Ready) return StatusCode(503, new { message = "Envio de e-mail indisponivel." });
        var user = await FindActiveAsync(request.Email);
        // The mailbox owner can recover even an unconfirmed account.
        if (user != null && _throttle.TryAcquire(user.Id))
            await _email.SendAsync(user.Email!, await _userManager.GeneratePasswordResetTokenAsync(user), true);
        return Accepted(new { message = "Se o endereco for elegivel, enviaremos as instrucoes." });
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Verify(VerifyEmailRequest request)
    {
        if (!_email.Ready) return StatusCode(503, new { message = "Verificacao indisponivel." });
        if (!AccountEmail.TryDecode(request.Token, out var token))
            return BadRequest(new { message = "Link invalido ou expirado." });
        var user = await FindActiveAsync(request.Email);
        if (user == null || user.EmailConfirmed || user.TwoFactorEnabled)
            return BadRequest(new { message = "Link invalido, expirado ou ja utilizado." });

        // Prevent a victim from confirming an account registered by somebody else.
        var password = await _signInManager.CheckPasswordSignInAsync(user, request.Password, true);
        if (!password.Succeeded)
            return BadRequest(new { message = "Senha ou link invalido." });
        var result = await _userManager.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
            return BadRequest(new { message = "Link invalido ou expirado." });
        return Ok(new { message = "E-mail confirmado. Entre na sua conta." });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Reset(ResetAccountPasswordRequest request)
    {
        if (!_email.Ready) return StatusCode(503, new { message = "Recuperacao indisponivel." });
        if (!AccountEmail.TryDecode(request.Token, out var token))
            return BadRequest(new { message = "Link invalido ou expirado." });
        var user = await FindActiveAsync(request.Email);
        if (user == null || user.TwoFactorEnabled)
            return BadRequest(new { message = "Link invalido ou expirado." });

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var result = await _userManager.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { message = "Nao foi possivel redefinir a senha.", errors = result.Errors.Select(e => e.Description) });
        // Successful reset proves possession of the email address, including for preempted signups.
        user.EmailConfirmed = true;
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        var updated = await _userManager.UpdateAsync(user);
        if (!updated.Succeeded)
            return Conflict(new { message = "Conta alterada. Solicite um novo link." });
        await transaction.CommitAsync();
        return Ok(new { message = "Senha redefinida. Entre novamente." });
    }

    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword(ChangeAccountPasswordRequest request)
    {
        var user = await CurrentAccountAsync();
        if (user == null || user.TwoFactorEnabled) return Unauthorized();
        var password = await _signInManager.CheckPasswordSignInAsync(user, request.CurrentPassword, true);
        if (!password.Succeeded)
            return BadRequest(new { message = "Senha atual invalida ou conta bloqueada." });
        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { message = "Nao foi possivel alterar a senha.", errors = result.Errors.Select(e => e.Description) });
        return Ok(new { message = "Senha alterada. Entre novamente." });
    }

    [HttpPut("profile")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile(UpdateAccountProfileRequest request)
    {
        var user = await CurrentAccountAsync();
        if (user == null) return Unauthorized();
        var name = request.Name.Trim();
        if (name.Length < 2) return BadRequest(new { message = "Informe um nome valido." });
        var domain = await _context.DomainUsers.SingleAsync(u => u.Id == user.DomainUserId);
        domain.Name = name;
        domain.SetUpdated();
        await _context.SaveChangesAsync();
        return Ok(new { name });
    }

    // Keep the public response generic to avoid disclosing account existence.
    // Never include addresses, user identifiers, tokens or credentials in logs.
    private async Task TrySendVerificationAsync(ApplicationUser? user)
    {
        if (user == null) { _log.LogInformation("DUO verification: no eligible active account."); return; }
        if (user.EmailConfirmed) { _log.LogInformation("DUO verification: already confirmed."); return; }
        if (!_email.Ready) { _log.LogWarning("DUO verification: mail configuration unavailable."); return; }
        if (!_throttle.TryAcquire(user.Id)) { _log.LogInformation("DUO verification: send throttled."); return; }
        _log.LogInformation("DUO verification: requesting provider delivery.");
        await _email.SendAsync(user.Email!, await _userManager.GenerateEmailConfirmationTokenAsync(user), false);
    }

    private async Task<ApplicationUser?> FindActiveAsync(string email)
    {
        var user = await _userManager.FindByEmailAsync(email.Trim());
        if (user == null || !await _context.DomainUsers.AnyAsync(u => u.Id == user.DomainUserId && u.IsActive))
            return null;
        return user;
    }

    private async Task<ApplicationUser?> CurrentAccountAsync()
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)) return null;
        return await _context.Users.SingleOrDefaultAsync(u => u.DomainUserId == id && u.DomainUser.IsActive);
    }
}

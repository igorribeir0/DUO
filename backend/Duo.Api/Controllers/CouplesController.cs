using System.Data;
using Duo.Api.Contracts.Couples;
using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Domain.Entities;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/couples")]
public class CouplesController : ControllerBase
{
    private readonly DuoDbContext _context;

    public CouplesController(DuoDbContext context)
    {
        _context = context;
    }

    [HttpPost("invite")]
    public async Task<IActionResult> Invite(
        CreateCoupleInvitationRequest request)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        if (request.Name.Trim().Length < 2)
            return BadRequest(new
            {
                message = "Informe um nome valido."
            });

        return await ExecuteAtomicAsync(async () =>
        {
            var existingMember = await _context.CoupleMembers
                .AnyAsync(x =>
                    x.UserId == userId.Value &&
                    x.IsActive);

            if (existingMember)
                return Conflict(new
                {
                    message = "Voce ja possui um casal ou convite pendente."
                });

            var couple = new Couple
            {
                Name = request.Name.Trim(),
                CreatedByUserId = userId.Value,
                IsActive = true
            };

            var member = new CoupleMember
            {
                CoupleId = couple.Id,
                UserId = userId.Value,
                IsActive = true,
                ShareBalance = false,
                ShareIncome = false,
                ShareExpenses = false
            };

            var invitation = new CoupleInvitation
            {
                CoupleId = couple.Id,
                InvitedByUserId = userId.Value,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            };

            _context.Couples.Add(couple);

            _context.CoupleMembers.Add(member);

            _context.CoupleInvitations.Add(invitation);

            await _context.SaveChangesAsync();

            return StatusCode(201, new
            {
                message = "Convite criado com sucesso.",
                coupleId = couple.Id,
                name = couple.Name,
                token = invitation.Token,
                expiresAt = invitation.ExpiresAt
            });
        });
    }

    [HttpPost("accept")]
    public async Task<IActionResult> Accept(
        AcceptCoupleInvitationRequest request)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        return await ExecuteAtomicAsync(async () =>
        {
            var token = request.Token
                .Trim()
                .ToUpperInvariant();

            var invitation = await _context.CoupleInvitations
                .Include(x => x.Couple)
                .FirstOrDefaultAsync(x => x.Token == token);

            if (invitation == null ||
                !invitation.IsValid() ||
                !invitation.Couple.IsActive)
            {
                return BadRequest(new
                {
                    message = "Convite invalido ou expirado."
                });
            }

            if (invitation.InvitedByUserId == userId.Value)
            {
                return BadRequest(new
                {
                    message = "Voce nao pode aceitar seu proprio convite."
                });
            }

            var alreadyLinked = await _context.CoupleMembers
                .AnyAsync(x =>
                    x.UserId == userId.Value &&
                    x.IsActive);

            if (alreadyLinked)
            {
                return Conflict(new
                {
                    message = "Voce ja possui um vinculo ativo."
                });
            }

            var members = await _context.CoupleMembers
                .Where(x =>
                    x.CoupleId == invitation.CoupleId &&
                    x.IsActive)
                .ToListAsync();

            if (members.Count != 1 ||
                members[0].UserId != invitation.InvitedByUserId ||
                invitation.Couple.LinkedAt != null)
            {
                return Conflict(new
                {
                    message = "Este casal nao permite novos integrantes."
                });
            }

            var inviterActive = await _context.DomainUsers
                .AnyAsync(x =>
                    x.Id == invitation.InvitedByUserId &&
                    x.IsActive);

            if (!inviterActive)
            {
                return BadRequest(new
                {
                    message = "Convite indisponivel."
                });
            }

            var member = new CoupleMember
            {
                CoupleId = invitation.CoupleId,
                UserId = userId.Value,
                IsActive = true,
                ShareBalance = false,
                ShareIncome = false,
                ShareExpenses = false
            };

            if (!invitation.IsValid())
            {
                return BadRequest(new
                {
                    message = "Convite expirado."
                });
            }

            invitation.Accept(userId.Value);

            invitation.Couple.LinkedAt = DateTime.UtcNow;
            invitation.Couple.SetUpdated();

            _context.CoupleMembers.Add(member);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Vinculo realizado com sucesso.",
                coupleId = invitation.CoupleId,
                name = invitation.Couple.Name,
                linkedAt = invitation.Couple.LinkedAt
            });
        });
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        var membership = await _context.CoupleMembers
            .AsNoTracking()
            .Include(x => x.Couple)
            .FirstOrDefaultAsync(x =>
                x.UserId == userId.Value &&
                x.IsActive &&
                x.Couple.IsActive);

        if (membership == null)
        {
            return Ok(new
            {
                hasCouple = false,
                status = "Single"
            });
        }

        var couple = membership.Couple;

        var members = await _context.CoupleMembers
            .AsNoTracking()
            .Where(x =>
                x.CoupleId == couple.Id &&
                x.IsActive &&
                x.User.IsActive)
            .Select(x => new
            {
                userId = x.UserId,
                name = x.User.Name,
                profileImageUrl = x.User.ProfileImageUrl,
                joinedAt = x.JoinedAt,
                isMe = x.UserId == userId.Value
            })
            .ToListAsync();

        var pendingInvitation = await _context.CoupleInvitations
            .AsNoTracking()
            .Where(x =>
                x.CoupleId == couple.Id &&
                x.Status == InvitationStatus.Pending)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                expiresAt = x.ExpiresAt
            })
            .FirstOrDefaultAsync();

        var isLinked = couple.LinkedAt.HasValue
            && members.Count == 2;

        var status = isLinked
            ? "Linked"
            : couple.LinkedAt.HasValue
                ? "Unavailable"
                : pendingInvitation != null &&
                  pendingInvitation.expiresAt > DateTime.UtcNow
                    ? "PendingInvitation"
                    : "InvitationExpired";

        return Ok(new
        {
            hasCouple = true,
            isLinked,
            status,
            coupleId = couple.Id,
            name = couple.Name,
            linkedAt = couple.LinkedAt,
            pendingInvitation,
            members,

            privacy = new
            {
                membership.ShareBalance,
                membership.ShareIncome,
                membership.ShareExpenses
            }
        });
    }

    [HttpPut("privacy")]
    public async Task<IActionResult> UpdatePrivacy(
        UpdateCouplePrivacyRequest request)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        return await ExecuteAtomicAsync(async () =>
        {
        var membership = await _context.CoupleMembers
            .FirstOrDefaultAsync(x =>
                x.UserId == userId.Value &&
                x.CoupleId == request.CoupleId &&
                x.IsActive &&
                x.Couple.IsActive &&
                x.Couple.LinkedAt != null);

        if (membership == null)
        {
            return NotFound(new
            {
                message = "Vinculo ativo nao encontrado."
            });
        }

        membership.ShareBalance = request.ShareBalance;
        membership.ShareIncome = request.ShareIncome;
        membership.ShareExpenses = request.ShareExpenses;

        membership.SetUpdated();

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Privacidade atualizada com sucesso.",
            membership.ShareBalance,
            membership.ShareIncome,
            membership.ShareExpenses
        });
        });
    }

    [HttpPost("cancel")]
    public async Task<IActionResult> Cancel([FromQuery] Guid? coupleId = null)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        return await ExecuteAtomicAsync(async () =>
        {
            var membership = await _context.CoupleMembers
                .Include(x => x.Couple)
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId.Value &&
                    (!coupleId.HasValue || x.CoupleId == coupleId.Value) &&
                    x.IsActive &&
                    x.Couple.IsActive);

            if (membership == null)
                return NotFound();

            var couple = membership.Couple;

            if (couple.LinkedAt.HasValue ||
                couple.CreatedByUserId != userId.Value)
            {
                return Conflict(new
                {
                    message = "Somente convites pendentes podem ser cancelados."
                });
            }

            var invitations = await _context.CoupleInvitations
                .Where(x =>
                    x.CoupleId == couple.Id &&
                    x.Status == InvitationStatus.Pending)
                .ToListAsync();

            foreach (var invitation in invitations)
            {
                invitation.Cancel();
            }

            couple.IsActive = false;
            couple.EndedAt = DateTime.UtcNow;
            couple.SetUpdated();

            membership.IsActive = false;
            membership.LeftAt = DateTime.UtcNow;
            membership.SetUpdated();

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Convite cancelado com sucesso."
            });
        });
    }

    [HttpPost("{coupleId:guid}/end")]
    public async Task<IActionResult> End(Guid coupleId, [FromServices] PrivatePhotos photos,
        [FromServices] ILogger<CouplesController> logger)
    {
        var userId = await CurrentUser.GetActiveUserIdAsync(User, _context);
        if (userId == null) return Unauthorized();

        var result = await ExecuteAtomicAsync(async () =>
        {
            var couple = await _context.Couples.Include(c => c.Members)
                .SingleOrDefaultAsync(c => c.Id == coupleId && c.LinkedAt != null &&
                    c.Members.Any(m => m.UserId == userId.Value &&
                        (m.IsActive || m.LeftAt != null)));
            if (couple == null) return NotFound();
            if (!couple.IsActive && couple.EndedAt.HasValue)
                return Ok(new { message = "Vinculo ja encerrado." });
            if (!couple.IsActive || !couple.Members.Any(m => m.UserId == userId.Value && m.IsActive))
                return NotFound();

            var now = DateTime.UtcNow;
            foreach (var member in couple.Members)
            {
                member.IsActive = false;
                member.LeftAt ??= now;
                member.ShareBalance = false;
                member.ShareIncome = false;
                member.ShareExpenses = false;
                member.SetUpdated();
            }

            var pending = await _context.CoupleInvitations.Where(i => i.CoupleId == coupleId &&
                i.Status == InvitationStatus.Pending).ToListAsync();
            foreach (var invitation in pending) invitation.Cancel();

            couple.IsActive = false;
            couple.EndedAt = now;
            couple.SetUpdated();
            await _context.SaveChangesAsync();

            return Ok(new { message = "Vinculo encerrado. Historico e dividas preservados.", endedAt = now });
        });
        if (result is OkObjectResult)
        {
            try { await photos.RemoveAsync(true, coupleId); }
            catch (IOException) { logger.LogWarning("Could not remove ended relationship cover."); }
            catch (UnauthorizedAccessException) { logger.LogWarning("Could not remove ended relationship cover."); }
        }
        return result;
    }

    private async Task<IActionResult> ExecuteAtomicAsync(
        Func<Task<IActionResult>> operation)
    {
        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            var result = await operation();

            await transaction.CommitAsync();

            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new
            {
                message = "Os dados foram alterados. Tente novamente."
            });
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                IsConflict(pg))
        {
            return Conflict(new
            {
                message = "O vinculo foi alterado. Tente novamente."
            });
        }
        catch (PostgresException ex)
            when (IsConflict(ex))
        {
            return Conflict(new
            {
                message = "Operacao concorrente. Tente novamente."
            });
        }
    }

    private static bool IsConflict(PostgresException ex)
    {
        return ex.SqlState ==
            PostgresErrorCodes.SerializationFailure ||

            ex.SqlState ==
            PostgresErrorCodes.UniqueViolation ||

            ex.SqlState ==
            PostgresErrorCodes.DeadlockDetected;
    }
}

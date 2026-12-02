using System.Data;
using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/photos")]
public sealed class PhotosController(DuoDbContext db, PrivatePhotos photos) : ControllerBase
{
    private IQueryable<Duo.Domain.Entities.CoupleMember> ActiveMembers(Guid id) =>
        db.CoupleMembers.Where(m => m.CoupleId == id && m.IsActive && m.User.IsActive &&
            m.Couple.IsActive && m.Couple.LinkedAt != null);

    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        if (!photos.Enabled) return Ok(new { enabled = false });
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var membership = await db.CoupleMembers.AsNoTracking().Where(m => m.UserId == user.Value &&
            m.IsActive && m.Couple.IsActive && m.Couple.LinkedAt != null)
            .Select(m => (Guid?)m.CoupleId).SingleOrDefaultAsync(ct);
        Guid? coupleId = null;
        Guid? partnerId = null;
        if (membership.HasValue)
        {
            var members = await ActiveMembers(membership.Value).Select(m => m.UserId).ToListAsync(ct);
            if (members.Count == 2 && members.Contains(user.Value))
            {
                coupleId = membership;
                partnerId = members.Single(m => m != user.Value);
            }
        }
        var profile = await photos.ReadAsync(false, user.Value, ct);
        var cover = coupleId.HasValue ? await photos.ReadAsync(true, coupleId.Value, ct) : null;
        var partner = partnerId.HasValue ? await photos.ReadAsync(false, partnerId.Value, ct) : null;
        await tx.CommitAsync(ct);
        // System.Text.Json encodes byte arrays as base64, never as a public URL.
        return Ok(new { enabled = true, profile, coupleId, cover, partnerId, partner });
    }

    [HttpPut("profile")]
    [EnableRateLimiting("photos")]
    [RequestSizeLimit(600 * 1024)]
    public async Task<IActionResult> Profile([FromForm] IFormFile photo, CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        var result = await Save(false, user.Value, photo, ct);
        if (result is OkObjectResult && !await db.DomainUsers.AnyAsync(x=>x.Id==user.Value && x.IsActive,ct))
        {
            await photos.RemoveAsync(false,user.Value,ct);
            return Unauthorized();
        }
        return result;
    }

    [HttpDelete("profile")]
    [EnableRateLimiting("photos")]
    public async Task<IActionResult> DeleteProfile(CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        if (!photos.Enabled) return NotFound();
        await photos.RemoveAsync(false, user.Value, ct);
        return Ok(new { message = "Foto removida." });
    }

    [HttpPut("couples/{id:guid}")]
    [EnableRateLimiting("photos")]
    [RequestSizeLimit(600 * 1024)]
    public async Task<IActionResult> Couple(Guid id, [FromForm] IFormFile photo, CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        var members = await ActiveMembers(id).Select(m => m.UserId).ToListAsync(ct);
        if (members.Count != 2 || !members.Contains(user.Value)) return NotFound();
        var result = await Save(true, id, photo, ct);
        // A concurrent unlink may have made the cover obsolete. It is never
        // served to a new relationship; remove the obsolete file when noticed.
        if (result is OkObjectResult && !await ActiveMembers(id).AnyAsync(m => m.UserId == user.Value, ct))
        {
            await photos.RemoveAsync(true, id, ct);
            return Conflict(new { message = "Vinculo encerrado." });
        }
        return result;
    }

    [HttpDelete("couples/{id:guid}")]
    [EnableRateLimiting("photos")]
    public async Task<IActionResult> DeleteCouple(Guid id, CancellationToken ct)
    {
        var user = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (user == null) return Unauthorized();
        // Former participants may remove an old cover, but never read or replace it.
        if (!await db.CoupleMembers.AnyAsync(m => m.CoupleId == id && m.UserId == user.Value &&
            m.Couple.LinkedAt != null && (m.IsActive || m.LeftAt != null), ct)) return NotFound();
        if (!photos.Enabled) return NotFound();
        await photos.RemoveAsync(true, id, ct);
        return Ok(new { message = "Foto do casal removida." });
    }

    private async Task<IActionResult> Save(bool couple, Guid id, IFormFile photo, CancellationToken ct)
    {
        if (!photos.Enabled) return StatusCode(503, new { message = "Armazenamento de fotos indisponivel." });
        if (photo.Length < 4 || photo.Length > PrivatePhotos.MaxBytes)
            return BadRequest(new { message = "Imagem muito grande ou invalida." });
        await using var stream = photo.OpenReadStream();
        if (!await photos.SaveAsync(couple, id, stream, ct))
            return BadRequest(new { message = "Envie uma imagem JPEG valida de ate 1200 pixels." });
        return Ok(new { message = "Foto atualizada." });
    }
}

using System.ComponentModel.DataAnnotations;
using System.Data;
using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Domain.Entities;
using Duo.Infrastructure.Identity;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
[Route("api/account/support")]
[EnableRateLimiting("membership")]
public sealed class SupportController(DuoDbContext db, SignInManager<ApplicationUser> signIn) : ControllerBase
{
    public sealed record NewRequest(Guid RequestId, string Kind,
        [Required,StringLength(2000,MinimumLength=10)] string Message,
        [StringLength(128)] string? Password);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var id=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(id==null)return Unauthorized();
        return Ok(await db.SupportRequests.AsNoTracking().Where(x=>x.UserId==id)
            .OrderByDescending(x=>x.CreatedAt).ThenBy(x=>x.Id).Take(100)
            .Select(x=>new {x.Id,x.Kind,x.Message,x.Status,x.Reply,x.CreatedAt,x.ReviewedAt}).ToListAsync(ct));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id,CancellationToken ct)
    {
        var user=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(user==null)return Unauthorized();
        var row=await db.SupportRequests.SingleOrDefaultAsync(x=>x.Id==id && x.UserId==user && x.Status=="open",ct);
        if(row==null)return NotFound();
        row.Status="cancelled";row.SetUpdated();
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return Conflict();}
        return NoContent();
    }

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Create(NewRequest request,CancellationToken ct)
    {
        var id=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(id==null)return Unauthorized();
        if(request.RequestId==Guid.Empty || request.Kind is not ("support" or "privacy" or "deletion") ||
            string.IsNullOrWhiteSpace(request.Message) || request.Message.Trim().Length<10)
            return BadRequest();
        if(request.Kind=="deletion")
        {
            if(string.IsNullOrWhiteSpace(request.Password))return BadRequest(new {message="Confirme sua senha."});
            var account=await db.Users.SingleOrDefaultAsync(x=>x.DomainUserId==id && x.DomainUser.IsActive,ct);
            if(account==null || account.TwoFactorEnabled || !(await signIn.CheckPasswordSignInAsync(account,request.Password,true)).Succeeded)
                return BadRequest(new {message="Senha invalida ou conta bloqueada."});
        }
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var existing=await db.SupportRequests.SingleOrDefaultAsync(x=>x.UserId==id && x.RequestId==request.RequestId,ct);
            if(existing!=null)
                return existing.Kind==request.Kind && existing.Message==request.Message.Trim()
                    ? Ok(new {existing.Id,existing.Status}) : Conflict();
            if(await db.SupportRequests.CountAsync(x=>x.UserId==id && x.Status=="open",ct)>=10 ||
               await db.SupportRequests.CountAsync(x=>x.UserId==id,ct)>=100)
                return Conflict(new {message="Limite de solicitacoes atingido. Acompanhe seus protocolos."});
            if(request.Kind=="deletion" && await db.SupportRequests.AnyAsync(x=>x.UserId==id && x.Kind=="deletion" && x.Status=="open",ct))
                return Conflict(new {message="Ja existe solicitacao de exclusao pendente."});
            var row=new SupportRequest{UserId=id.Value,RequestId=request.RequestId,Kind=request.Kind,Message=request.Message.Trim()};
            db.SupportRequests.Add(row); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return Ok(new {row.Id,row.Status});
        }
        catch(Exception ex) when(BillingAccess.Conflict(ex)){return Conflict(new {message="Atualize seus protocolos antes de repetir."});}
    }
}
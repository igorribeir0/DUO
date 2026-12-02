using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController,Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[Route("api/account/reminders")]
[EnableRateLimiting("membership")]
public sealed class ReminderController(DuoDbContext db,AccountEmail mail,IConfiguration config):ControllerBase
{
    public sealed record Preference(bool Enabled);
    private bool Available=>mail.Ready&&config.GetValue<bool>("Duo:Reminders:Enabled");
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var id=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(id==null)return Unauthorized();
        var pref=await db.Users.AsNoTracking().Where(x=>x.DomainUserId==id).Select(x=>new{x.BillReminderEnabled,x.EmailConfirmed}).SingleOrDefaultAsync(ct);
        return pref==null?Unauthorized():Ok(new{enabled=pref.BillReminderEnabled,available=Available&&pref.EmailConfirmed});
    }
    [HttpPut]
    public async Task<IActionResult> Set(Preference request,CancellationToken ct)
    {
        var id=await CurrentUser.GetActiveUserIdAsync(User,db);
        if(id==null)return Unauthorized();
        if(request.Enabled&&!Available)return StatusCode(503,new{message="Lembretes externos indisponiveis."});
        var count=await db.Users.Where(x=>x.DomainUserId==id && (!request.Enabled||x.EmailConfirmed))
            .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.BillReminderEnabled,request.Enabled),ct);
        return count==1?NoContent():BadRequest();
    }
}
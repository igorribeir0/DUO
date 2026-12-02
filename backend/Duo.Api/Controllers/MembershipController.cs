using Duo.Api.Helpers;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/membership")]
[EnableRateLimiting("membership")]
public sealed class MembershipController(DuoDbContext db, IConfiguration config) : ControllerBase
{
    [HttpGet("plans"), AllowAnonymous]
    public IActionResult Plans()
    {
        var individual = config.GetValue<int>("Duo:Billing:IndividualMonthlyCents");
        var couple = config.GetValue<int>("Duo:Billing:CoupleMonthlyCents");
        var valid = MembershipRules.ValidPrices(individual, couple);
        return Ok(new { currency = "BRL", checkoutAvailable = false,
            individualMonthlyCents = valid ? (int?)individual : null,
            coupleMonthlyCents = valid ? (int?)couple : null,
            savingsCents = valid ? (int?)MembershipRules.SavingsCents(individual, couple) : null,
            individualSeats = 1, coupleSeats = 2 });
    }

    [HttpGet("me"), Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        var now = DateTimeOffset.UtcNow;
        var pass = await db.CourtesyPasses.AsNoTracking().Where(x => x.UserId == id.Value &&
            x.RevokedAt == null && x.StartsAt <= now && (x.EndsAt == null || x.EndsAt > now))
            .Select(x => new { x.StartsAt, x.EndsAt }).SingleOrDefaultAsync(ct);
        // During the controlled pilot access is unchanged. This is not a paid subscription.
        // Only a verified provider event may activate paid access in a future billing implementation.
        return Ok(new { kind = pass != null ? "courtesy" : "pilot", courtesy = pass, checkoutAvailable = false });
    }
}

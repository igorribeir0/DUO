using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Duo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Helpers;

public static class CurrentUser
{
    public static async Task<Guid?> GetActiveUserIdAsync(
        ClaimsPrincipal principal,
        DuoDbContext context)
    {
        var claim = principal.FindFirstValue(
            JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(claim, out var userId))
            return null;

        var exists = await context.DomainUsers
            .AnyAsync(x =>
                x.Id == userId &&
                x.IsActive);

        return exists ? userId : null;
    }
}

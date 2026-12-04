using System.Security.Claims;
using BackendApi.Services.Auth;

namespace BackendApi.Authorization;

// Replaces the role, permission, team and admin claims of a validated token with the current database values,
// so a token issued before a role, permission or team change behaves like one issued after it.
public static class TokenClaimsRefresher
{
    // Returns false when the user no longer exists, so the caller can reject the token.
    public static async Task<bool> RefreshAsync(ClaimsIdentity identity, int userId, IServiceProvider services)
    {
        var accessClaims = await services.GetRequiredService<IUserService>().GetAccessClaimsAsync(userId);
        if (accessClaims is null) return false;

        foreach (var claim in identity.Claims.Where(c => UserService.AccessClaimTypes.Contains(c.Type)).ToList())
            identity.RemoveClaim(claim);

        identity.AddClaims(accessClaims);
        return true;
    }
}

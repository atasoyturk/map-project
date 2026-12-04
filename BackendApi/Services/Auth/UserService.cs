using System.Security.Claims;
using BackendApi.Data;
using BackendApi.DTOs.Auth;
using BackendApi.Services.Permission;
using Microsoft.EntityFrameworkCore;

namespace BackendApi.Services.Auth;

public sealed class UserService : IUserService
{
    // Every claim type GetAccessClaimsAsync can emit; the per-request refresh replaces exactly these.
    public static readonly string[] AccessClaimTypes = [ClaimTypes.Role, "permission", "team_id", "admin_access"];

    private readonly AppDbContext       _context;
    private readonly IPermissionService _permissionService;

    public UserService(AppDbContext context, IPermissionService permissionService)
    {
        _context           = context;
        _permissionService = permissionService;
    }

    // Role, permission, team and admin claims from the current database state; null if the user does not exist.
    // Used both when issuing a token at login and when refreshing a validated token on every request.
    public async Task<IList<Claim>?> GetAccessClaimsAsync(int userId)
    {
        var user = await _context.Users
                       .Where(u => u.Id == userId)
                       .Select(u => new { u.TeamId })
                       .SingleOrDefaultAsync();
        if (user is null) return null;

        var roles       = await GetUserRolesAsync(userId);
        var permissions = (await _permissionService.GetEffectivePermissionsAsync(userId))
                              .Where(p => p.IsGranted)
                              .Select(p => p.Name)
                              .ToList();

        var claims = new List<Claim>();
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        claims.AddRange(permissions.Select(p => new Claim("permission", p)));

        if (user.TeamId is not null)
            claims.Add(new Claim("team_id", user.TeamId.Value.ToString()));

        if (permissions.Contains("admin_access"))
            claims.Add(new Claim("admin_access", "true"));

        return claims;
    }

    public async Task<IList<string>> GetUserRolesAsync(int userId) =>
        await _context.UserRoles
            .Where(ur => ur.UserId == userId)
            .Include(ur => ur.Role)
            .Select(ur => ur.Role.Name)
            .ToListAsync();
    
    public async Task<IList<UserLookupDto>> GetLookupAsync() =>
    await (from u in _context.Users
           join t in _context.Teams on u.TeamId equals t.Id into teamJoin
           from t in teamJoin.DefaultIfEmpty()
           where !u.IsDeleted
           select new UserLookupDto(u.Id, u.Email, t != null ? t.Name : null))
          .ToListAsync();

}
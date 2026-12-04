using BackendApi.Data;
using BackendApi.DTOs.Auth;
using Microsoft.EntityFrameworkCore;

namespace BackendApi.Services.Auth;

public sealed class UserService : IUserService
{
    private readonly AppDbContext _context;

    public UserService(AppDbContext context) => _context = context;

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
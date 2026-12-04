using System.Security.Claims;
using BackendApi.DTOs.Auth;

namespace BackendApi.Services.Auth;

public interface IUserService
{
    Task<IList<string>> GetUserRolesAsync(int userId);
    Task<IList<UserLookupDto>> GetLookupAsync();
    Task<IList<Claim>?> GetAccessClaimsAsync(int userId);
}

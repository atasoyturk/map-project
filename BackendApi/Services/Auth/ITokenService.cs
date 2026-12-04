using System.Security.Claims;

namespace BackendApi.Services.Auth;

public interface ITokenService
{
    string GenerateToken(string userId, string email, IEnumerable<Claim> accessClaims);
}

using Microsoft.AspNetCore.Mvc;
using BackendApi.DTOs.Auth;
using BackendApi.Repositories;
using BackendApi.Services.Auth;

namespace BackendApi.Controllers.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IUserRepository    _userRepository;
    private readonly IUserService       _userService;
    private readonly ITokenService      _tokenService;

    public AuthController(
        IUserRepository    userRepository,
        IUserService       userService,
        ITokenService      tokenService)
    {
        _userRepository     = userRepository;
        _userService        = userService;
        _tokenService       = tokenService;
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request)
    {
        var user = await _userRepository.GetByEmailAsync(request.Email);
        if (user is null || !user.IsActive || user.IsDeleted || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return Unauthorized();

        var accessClaims = await _userService.GetAccessClaimsAsync(user.Id);
        var token        = _tokenService.GenerateToken(user.Id.ToString(), user.Email, accessClaims!);
        return Ok(new LoginResponseDto(token));
    }
}
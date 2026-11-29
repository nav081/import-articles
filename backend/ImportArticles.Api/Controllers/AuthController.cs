using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDb db, IPasswordHasher<AppUser> hasher, TokenService tokens, AccessService access) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.Password.Length < 8)
            return BadRequest(new { error = "Name is required and the password must be at least 8 characters." });

        if (await db.Users.Find(u => u.Email == email).AnyAsync(ct))
            return Conflict(new { error = "An account with this email already exists." });

        var user = new AppUser
        {
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            Roles = [Permissions.MemberRoleName],
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        await db.Users.InsertOneAsync(user, cancellationToken: ct);

        var dto = await ToDto(user.Id, ct);
        return dto is null ? StatusCode(500) : Ok(new AuthResponse(tokens.Create(user), dto));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.Find(u => u.Email == email).FirstOrDefaultAsync(ct);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return Unauthorized(new { error = "Invalid email or password." });

        if (!user.IsActive)
            return Unauthorized(new { error = "This account has been disabled." });

        var dto = await ToDto(user.Id, ct);
        return dto is null ? StatusCode(500) : Ok(new AuthResponse(tokens.Create(user), dto));
    }

    [HttpGet("me")]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var userId = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (userId is null) return Unauthorized();
        var dto = await ToDto(userId, ct);
        return dto is null ? Unauthorized() : Ok(dto);
    }

    private async Task<UserDto?> ToDto(string userId, CancellationToken ct)
    {
        var profile = await access.GetProfileAsync(userId, ct);
        if (profile is null) return null;
        return new UserDto(profile.UserId, profile.Email, profile.DisplayName, profile.IsActive,
            profile.Roles, profile.Permissions.OrderBy(p => p).ToList());
    }
}

using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Options;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    AppDb db,
    IPasswordHasher<AppUser> hasher,
    TokenService tokens,
    AccessService access,
    IEmailSender email,
    IOptions<JwtOptions> jwt,
    ILogger<AuthController> logger) : ControllerBase
{
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private const int MaxOtpAttempts = 5;
    private const string ForgotMessage = "If an account exists for that email, a reset code has been sent.";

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

    /// <summary>Emails a one-time reset code. Always returns the same response so callers cannot discover which emails are registered.</summary>
    [HttpPost("password/forgot")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        var address = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.Find(u => u.Email == address).FirstOrDefaultAsync(ct);
        var now = DateTime.UtcNow;

        if (user is not null && user.IsActive && (user.PasswordResetRequestedAt is null || now - user.PasswordResetRequestedAt >= ResendCooldown))
        {
            var otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            await db.Users.UpdateOneAsync(u => u.Id == user.Id, Builders<AppUser>.Update
                .Set(u => u.PasswordResetOtpHash, HashOtp(user.Id, otp))
                .Set(u => u.PasswordResetOtpExpiresAt, now.Add(OtpLifetime))
                .Set(u => u.PasswordResetRequestedAt, now)
                .Set(u => u.PasswordResetAttempts, 0), cancellationToken: ct);

            try
            {
                await email.SendPasswordResetOtpAsync(user.Email, user.DisplayName, otp, (int)OtpLifetime.TotalMinutes, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not send password reset email to {UserId}", user.Id);
            }
        }

        return Ok(new { message = ForgotMessage });
    }

    [HttpPost("password/reset")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        if (request.NewPassword.Length < 8)
            return BadRequest(new { error = "The new password must be at least 8 characters." });

        var address = request.Email.Trim().ToLowerInvariant();
        var invalid = BadRequest(new { error = "The code is invalid or has expired. Request a new code and try again." });

        var user = await db.Users.Find(u => u.Email == address).FirstOrDefaultAsync(ct);
        if (user is null || !user.IsActive || user.PasswordResetOtpHash is null || user.PasswordResetOtpExpiresAt < DateTime.UtcNow)
            return invalid;
        if (user.PasswordResetAttempts >= MaxOtpAttempts)
            return invalid;

        var supplied = Encoding.UTF8.GetBytes(HashOtp(user.Id, request.Otp.Trim()));
        var expected = Encoding.UTF8.GetBytes(user.PasswordResetOtpHash);
        if (!CryptographicOperations.FixedTimeEquals(supplied, expected))
        {
            await db.Users.UpdateOneAsync(u => u.Id == user.Id,
                Builders<AppUser>.Update.Inc(u => u.PasswordResetAttempts, 1), cancellationToken: ct);
            return invalid;
        }

        user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
        await db.Users.UpdateOneAsync(u => u.Id == user.Id, Builders<AppUser>.Update
            .Set(u => u.PasswordHash, user.PasswordHash)
            .Set(u => u.PasswordResetOtpHash, null)
            .Set(u => u.PasswordResetOtpExpiresAt, null)
            .Set(u => u.PasswordResetRequestedAt, null)
            .Set(u => u.PasswordResetAttempts, 0), cancellationToken: ct);

        return Ok(new { message = "Your password has been reset. You can log in with the new password." });
    }

    private string HashOtp(string userId, string otp)
    {
        var key = Encoding.UTF8.GetBytes(jwt.Value.Key);
        var hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{userId}:{otp}"));
        return Convert.ToHexString(hash);
    }

    private async Task<UserDto?> ToDto(string userId, CancellationToken ct)
    {
        var profile = await access.GetProfileAsync(userId, ct);
        if (profile is null) return null;
        return new UserDto(profile.UserId, profile.Email, profile.DisplayName, profile.IsActive,
            profile.Roles, profile.Permissions.OrderBy(p => p).ToList());
    }
}

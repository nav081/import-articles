using System.Security.Claims;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace ImportArticles.Api.Security;

public sealed record AccessProfile(
    string UserId,
    string Email,
    string DisplayName,
    bool IsActive,
    IReadOnlyList<string> Roles,
    IReadOnlySet<string> Permissions);

/// <summary>
/// Resolves a user's roles and effective permissions from MongoDB. Cached briefly so
/// role changes made in the admin panel take effect within about a minute.
/// </summary>
public class AccessService(AppDb db, IMemoryCache cache)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    public async Task<AccessProfile?> GetProfileAsync(string userId, CancellationToken ct = default)
    {
        var key = CacheKey(userId);
        if (cache.TryGetValue(key, out AccessProfile? cached)) return cached;

        var user = await db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync(ct);
        if (user is null) return null;

        var roles = user.Roles.Count == 0
            ? []
            : await db.Roles.Find(Builders<RoleDef>.Filter.In(r => r.Name, user.Roles)).ToListAsync(ct);

        var profile = new AccessProfile(
            user.Id, user.Email, user.DisplayName, user.IsActive,
            user.Roles.ToList(),
            roles.SelectMany(r => r.Permissions).ToHashSet());

        cache.Set(key, profile, CacheDuration);
        return profile;
    }

    public void Invalidate(string userId) => cache.Remove(CacheKey(userId));

    public async Task InvalidateUsersWithRoleAsync(string roleName, CancellationToken ct = default)
    {
        var ids = await db.Users.Find(u => u.Roles.Contains(roleName)).Project(u => u.Id).ToListAsync(ct);
        foreach (var id in ids) Invalidate(id);
    }

    private static string CacheKey(string userId) => $"access:{userId}";
}

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionHandler(AccessService access) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userId = context.User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub);
        if (string.IsNullOrEmpty(userId)) return;

        var profile = await access.GetProfileAsync(userId);
        if (profile is { IsActive: true } && profile.Permissions.Contains(requirement.Permission))
            context.Succeed(requirement);
    }
}

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(Permissions.PolicyPrefix, StringComparison.Ordinal))
        {
            var permission = policyName[Permissions.PolicyPrefix.Length..];
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return base.GetPolicyAsync(policyName);
    }
}

/// <summary>Requires the caller to hold the given permission (checked against role data in MongoDB).</summary>
public sealed class RequiresPermissionAttribute : AuthorizeAttribute
{
    public RequiresPermissionAttribute(string permission)
    {
        Policy = Permissions.PolicyPrefix + permission;
    }
}

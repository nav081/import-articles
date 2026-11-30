using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminController(AppDb db, AccessService access, AuditService audit) : ControllerBase
{
    private string ActorId => User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value ?? "";

    // ---------- Dashboard ----------

    [HttpGet("dashboard")]
    [RequiresPermission(Permissions.AdminAccess)]
    public async Task<ActionResult<DashboardDto>> Dashboard(CancellationToken ct)
    {
        var published = await db.Articles.CountDocumentsAsync(a => a.Status == ArticleStatus.Published, cancellationToken: ct);
        var inReview = await db.Articles.CountDocumentsAsync(a => a.Status == ArticleStatus.InReview, cancellationToken: ct);
        var drafts = await db.Articles.CountDocumentsAsync(a => a.Status == ArticleStatus.Draft, cancellationToken: ct);
        var members = await db.Users.CountDocumentsAsync(FilterDefinition<AppUser>.Empty, cancellationToken: ct);
        var paid = await db.Orders.Find(o => o.Status == OrderStatus.Paid).Project(o => o.Amount).ToListAsync(ct);

        return Ok(new DashboardDto(published, inReview, drafts, members, paid.Count, paid.Sum()));
    }

    // ---------- Audit log ----------

    [HttpGet("audit-log")]
    [RequiresPermission(Permissions.AuditView)]
    public async Task<ActionResult<IReadOnlyList<AuditEntryDto>>> AuditLog([FromQuery] int limit = 200, CancellationToken ct = default)
    {
        var entries = await db.AuditLog.Find(_ => true).SortByDescending(e => e.At)
            .Limit(Math.Clamp(limit, 1, 500)).ToListAsync(ct);
        return Ok(entries.Select(e => new AuditEntryDto(e.Id, e.At, e.ActorEmail, e.Action, e.Target, e.Details)).ToList());
    }

    // ---------- Users ----------

    [HttpGet("users")]
    [RequiresPermission(Permissions.UsersManage)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> Users(CancellationToken ct)
    {
        var users = await db.Users.Find(_ => true).SortBy(u => u.Email).ToListAsync(ct);
        return Ok(users.Select(u => new UserDto(u.Id, u.Email, u.DisplayName, u.IsActive, u.Roles, [])).ToList());
    }

    [HttpPut("users/{id}")]
    [RequiresPermission(Permissions.UsersManage)]
    public async Task<ActionResult<UserDto>> UpdateUser(string id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await db.Users.Find(u => u.Id == id).FirstOrDefaultAsync(ct);
        if (user is null) return NotFound();

        var selfId = User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
        if (selfId == id && request.IsActive == false)
            return BadRequest(new { error = "You cannot disable your own account." });

        if (request.Roles is not null)
        {
            var roles = request.Roles.Distinct().ToList();
            var known = await db.Roles.Find(Builders<RoleDef>.Filter.In(r => r.Name, roles)).CountDocumentsAsync(ct);
            if (known != roles.Count) return BadRequest(new { error = "One or more roles do not exist." });
            if (selfId == id && user.Roles.Contains(Permissions.AdminRoleName) && !roles.Contains(Permissions.AdminRoleName))
                return BadRequest(new { error = "You cannot remove your own Admin role." });
            user.Roles = roles;
        }

        if (!string.IsNullOrWhiteSpace(request.DisplayName)) user.DisplayName = request.DisplayName.Trim();
        if (request.IsActive is { } active) user.IsActive = active;

        await db.Users.ReplaceOneAsync(u => u.Id == id, user, cancellationToken: ct);
        access.Invalidate(id);
        await audit.RecordAsync(selfId ?? "", "user.update", user.Email,
            $"roles=[{string.Join(", ", user.Roles)}] active={user.IsActive}", ct);
        return Ok(new UserDto(user.Id, user.Email, user.DisplayName, user.IsActive, user.Roles, []));
    }

    // ---------- Roles & permissions ----------

    [HttpGet("permissions")]
    [RequiresPermission(Permissions.RolesManage)]
    public ActionResult<IReadOnlyList<PermissionDto>> PermissionCatalogue() =>
        Ok(Permissions.Descriptions.Select(p => new PermissionDto(p.Key, p.Value)).ToList());

    [HttpGet("roles")]
    [RequiresPermission(Permissions.RolesManage)]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> Roles(CancellationToken ct)
    {
        var roles = await db.Roles.Find(_ => true).SortBy(r => r.Name).ToListAsync(ct);
        return Ok(roles.Select(r => new RoleDto(r.Name, r.Description, r.Permissions)).ToList());
    }

    [HttpPost("roles")]
    [RequiresPermission(Permissions.RolesManage)]
    public async Task<ActionResult<RoleDto>> CreateRole(RoleRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length < 2) return BadRequest(new { error = "Role name must be at least 2 characters." });
        if (await db.Roles.Find(r => r.Name == name).AnyAsync(ct))
            return Conflict(new { error = "A role with this name already exists." });

        var role = new RoleDef
        {
            Name = name,
            Description = request.Description?.Trim() ?? "",
            Permissions = ValidPermissions(request.Permissions),
        };
        await db.Roles.InsertOneAsync(role, cancellationToken: ct);
        await audit.RecordAsync(ActorId, "role.create", role.Name,
            string.Join(", ", role.Permissions), ct);
        return Ok(new RoleDto(role.Name, role.Description, role.Permissions));
    }

    [HttpPut("roles/{name}")]
    [RequiresPermission(Permissions.RolesManage)]
    public async Task<ActionResult<RoleDto>> UpdateRole(string name, RoleRequest request, CancellationToken ct)
    {
        var role = await db.Roles.Find(r => r.Name == name).FirstOrDefaultAsync(ct);
        if (role is null) return NotFound();

        role.Description = request.Description?.Trim() ?? "";
        // The Admin role always keeps every permission so the panel cannot lock itself out.
        role.Permissions = name == Permissions.AdminRoleName
            ? Permissions.Descriptions.Keys.ToList()
            : ValidPermissions(request.Permissions);

        await db.Roles.ReplaceOneAsync(r => r.Name == name, role, cancellationToken: ct);
        await access.InvalidateUsersWithRoleAsync(name, ct);
        await audit.RecordAsync(ActorId, "role.update", name,
            string.Join(", ", role.Permissions), ct);
        return Ok(new RoleDto(role.Name, role.Description, role.Permissions));
    }

    [HttpDelete("roles/{name}")]
    [RequiresPermission(Permissions.RolesManage)]
    public async Task<IActionResult> DeleteRole(string name, CancellationToken ct)
    {
        if (name is Permissions.AdminRoleName or Permissions.MemberRoleName)
            return BadRequest(new { error = "Built-in roles cannot be deleted." });
        if (await db.Users.Find(u => u.Roles.Contains(name)).AnyAsync(ct))
            return Conflict(new { error = "Remove this role from all users before deleting it." });

        await db.Roles.DeleteOneAsync(r => r.Name == name, ct);
        await audit.RecordAsync(ActorId, "role.delete", name, "", ct);
        return NoContent();
    }

    private static List<string> ValidPermissions(List<string>? requested) =>
        (requested ?? []).Where(Permissions.IsValid).Distinct().ToList();
}

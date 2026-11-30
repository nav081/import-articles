using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

/// <summary>Delivery addresses of the signed-in member. Every action works only on the caller's own document.</summary>
[ApiController]
[Route("api/me/addresses")]
[Authorize]
public class AddressesController(AppDb db) : ControllerBase
{
    public const int MaxAddresses = 10;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserAddress>>> List(CancellationToken ct)
    {
        var user = await LoadAsync(ct);
        if (user is null) return Unauthorized();
        return Ok(Sorted(user.Addresses));
    }

    [HttpPost]
    public async Task<ActionResult<UserAddress>> Add(AddressRequest request, CancellationToken ct)
    {
        var error = Validate(request);
        if (error is not null) return BadRequest(new { error });

        var user = await LoadAsync(ct);
        if (user is null) return Unauthorized();
        if (user.Addresses.Count >= MaxAddresses)
            return BadRequest(new { error = $"You can save up to {MaxAddresses} addresses." });

        var address = Apply(new UserAddress(), request);
        address.IsDefault = request.IsDefault || user.Addresses.Count == 0;
        if (address.IsDefault) user.Addresses.ForEach(a => a.IsDefault = false);
        user.Addresses.Add(address);

        await SaveAsync(user, ct);
        return Ok(address);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<UserAddress>> Update(string id, AddressRequest request, CancellationToken ct)
    {
        var error = Validate(request);
        if (error is not null) return BadRequest(new { error });

        var user = await LoadAsync(ct);
        if (user is null) return Unauthorized();
        var address = user.Addresses.FirstOrDefault(a => a.Id == id);
        if (address is null) return NotFound();

        Apply(address, request);
        if (request.IsDefault) MakeDefault(user, address);

        await SaveAsync(user, ct);
        return Ok(address);
    }

    [HttpPost("{id}/default")]
    public async Task<ActionResult<IReadOnlyList<UserAddress>>> SetDefault(string id, CancellationToken ct)
    {
        var user = await LoadAsync(ct);
        if (user is null) return Unauthorized();
        var address = user.Addresses.FirstOrDefault(a => a.Id == id);
        if (address is null) return NotFound();

        MakeDefault(user, address);
        await SaveAsync(user, ct);
        return Ok(Sorted(user.Addresses));
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult<IReadOnlyList<UserAddress>>> Delete(string id, CancellationToken ct)
    {
        var user = await LoadAsync(ct);
        if (user is null) return Unauthorized();
        var address = user.Addresses.FirstOrDefault(a => a.Id == id);
        if (address is null) return NotFound();

        user.Addresses.Remove(address);
        if (address.IsDefault && user.Addresses.Count > 0) user.Addresses[0].IsDefault = true;

        await SaveAsync(user, ct);
        return Ok(Sorted(user.Addresses));
    }

    private string CurrentUserId() => User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "";

    private async Task<AppUser?> LoadAsync(CancellationToken ct) =>
        await db.Users.Find(u => u.Id == CurrentUserId()).FirstOrDefaultAsync(ct);

    private Task SaveAsync(AppUser user, CancellationToken ct) =>
        db.Users.UpdateOneAsync(u => u.Id == user.Id,
            Builders<AppUser>.Update.Set(u => u.Addresses, user.Addresses), cancellationToken: ct);

    private static void MakeDefault(AppUser user, UserAddress address)
    {
        user.Addresses.ForEach(a => a.IsDefault = false);
        address.IsDefault = true;
    }

    private static List<UserAddress> Sorted(IEnumerable<UserAddress> addresses) =>
        addresses.OrderByDescending(a => a.IsDefault).ThenBy(a => a.CreatedAt).ToList();

    private static UserAddress Apply(UserAddress address, AddressRequest request)
    {
        address.Label = request.Label.Trim();
        address.FullName = request.FullName.Trim();
        address.Phone = request.Phone.Trim();
        address.Line1 = request.Line1.Trim();
        address.Line2 = request.Line2.Trim();
        address.City = request.City.Trim();
        address.State = request.State.Trim();
        address.Pincode = request.Pincode.Trim();
        return address;
    }

    private static string? Validate(AddressRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.FullName)) return "Full name is required.";
        if (string.IsNullOrWhiteSpace(r.Phone) || r.Phone.Trim().Count(char.IsDigit) < 10) return "Enter a phone number with at least 10 digits.";
        if (string.IsNullOrWhiteSpace(r.Line1)) return "Address line 1 is required.";
        if (string.IsNullOrWhiteSpace(r.City)) return "City is required.";
        if (string.IsNullOrWhiteSpace(r.State)) return "State is required.";
        if (r.Pincode?.Trim().Length != 6 || !r.Pincode.Trim().All(char.IsDigit)) return "PIN code must be 6 digits.";
        return null;
    }
}

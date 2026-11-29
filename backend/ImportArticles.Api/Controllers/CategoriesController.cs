using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(AppDb db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Category>>> List(CancellationToken ct) =>
        Ok(await db.Categories.Find(_ => true).SortBy(c => c.Name).ToListAsync(ct));

    [HttpPost]
    [RequiresPermission(Permissions.CategoriesManage)]
    public async Task<ActionResult<Category>> Create(CategoryRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return BadRequest(new { error = "Name is required." });

        var category = new Category
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim() ?? "",
            Slug = Slug.From(request.Name),
        };
        if (await db.Categories.Find(c => c.Slug == category.Slug).AnyAsync(ct))
            return Conflict(new { error = "A category with a similar name already exists." });

        await db.Categories.InsertOneAsync(category, cancellationToken: ct);
        return Ok(category);
    }

    [HttpPut("{id}")]
    [RequiresPermission(Permissions.CategoriesManage)]
    public async Task<ActionResult<Category>> Update(string id, CategoryRequest request, CancellationToken ct)
    {
        var category = await db.Categories.Find(c => c.Id == id).FirstOrDefaultAsync(ct);
        if (category is null) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Name)) return BadRequest(new { error = "Name is required." });

        category.Name = request.Name.Trim();
        category.Description = request.Description?.Trim() ?? "";
        await db.Categories.ReplaceOneAsync(c => c.Id == id, category, cancellationToken: ct);

        // Keep denormalised names on articles in sync with the category.
        await db.Articles.UpdateManyAsync(a => a.CategoryId == id,
            Builders<Article>.Update.Set(a => a.CategoryName, category.Name),
            cancellationToken: ct);
        return Ok(category);
    }

    [HttpDelete("{id}")]
    [RequiresPermission(Permissions.CategoriesManage)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        if (await db.Articles.Find(a => a.CategoryId == id).AnyAsync(ct))
            return Conflict(new { error = "Move or delete the articles in this category first." });

        await db.Categories.DeleteOneAsync(c => c.Id == id, ct);
        return NoContent();
    }
}

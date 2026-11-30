using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using MongoDB.Driver;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace ImportArticles.Api.Controllers;

[ApiController]
[Route("api/articles")]
public class ArticlesController(AppDb db, AccessService access, ImageStorage images) : ControllerBase
{
    private const int MaxImages = 10;

    // ---------- Public reading ----------

    [HttpGet]
    public async Task<ActionResult<ListResponse<Article>>> List(
        [FromQuery] string? category, [FromQuery] string? q,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var filters = new List<FilterDefinition<Article>>
        {
            Builders<Article>.Filter.Eq(a => a.Status, ArticleStatus.Published),
        };
        if (!string.IsNullOrWhiteSpace(category))
            filters.Add(Builders<Article>.Filter.Eq(a => a.CategorySlug, category));
        if (!string.IsNullOrWhiteSpace(q))
            filters.Add(Builders<Article>.Filter.Regex(a => a.Title, new MongoDB.Bson.BsonRegularExpression(Regex.Escape(q.Trim()), "i")));

        var filter = Builders<Article>.Filter.And(filters);
        var total = await db.Articles.CountDocumentsAsync(filter, cancellationToken: ct);
        var items = await db.Articles.Find(filter)
            .SortByDescending(a => a.SoldCount)
            .ThenByDescending(a => a.PublishedAt)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .Project<Article>(PublicCardProjection)
            .ToListAsync(ct);

        return Ok(new ListResponse<Article>(items, total, page, pageSize));
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<Article>> GetPublished(string slug, CancellationToken ct)
    {
        var article = await db.Articles.Find(a => a.Slug == slug && a.Status == ArticleStatus.Published).FirstOrDefaultAsync(ct);
        if (article is null) return NotFound();

        StripCostInputs(article);
        return Ok(article);
    }

    [HttpGet("{slug}/landed-cost")]
    public async Task<ActionResult<LandedCostQuote>> Quote(string slug, [FromQuery] int quantity = 1, CancellationToken ct = default)
    {
        var article = await db.Articles.Find(a => a.Slug == slug && a.Status == ArticleStatus.Published).FirstOrDefaultAsync(ct);
        if (article is null || article.PriceTiers.Count == 0) return NotFound();
        if (quantity < 1 || quantity > 1_000_000) return BadRequest(new { error = "Quantity must be between 1 and 1,000,000." });

        var rates = await db.LandedCostSettings.Find(s => s.Id == LandedCostSettings.LandedCostSettingsId).FirstOrDefaultAsync(ct)
                    ?? new LandedCostSettings();
        return Ok(LandedCost.Quote(article, rates, quantity));
    }

    // ---------- Authoring (authors, editors, admins) ----------

    [HttpGet("manage")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    public async Task<ActionResult<IReadOnlyList<Article>>> ManageList(CancellationToken ct)
    {
        var userId = CurrentUserId();
        var filter = await CanManageAllAsync(userId, ct)
            ? Builders<Article>.Filter.Empty
            : Builders<Article>.Filter.Eq(a => a.AuthorId, userId);

        var items = await db.Articles.Find(filter)
            .SortByDescending(a => a.UpdatedAt)
            .Project<Article>(Builders<Article>.Projection.Exclude(a => a.Content))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpGet("manage/{id}")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    public async Task<ActionResult<Article>> ManageGet(string id, CancellationToken ct)
    {
        var article = await FindOwnedAsync(id, requireEditable: false, ct);
        return article.Error ?? Ok(article.Article);
    }

    [HttpPost("manage")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    public async Task<ActionResult<Article>> Create(ArticleRequest request, CancellationToken ct)
    {
        var user = await access.GetProfileAsync(CurrentUserId(), ct);
        if (user is null) return Unauthorized();

        var article = new Article
        {
            Slug = await Slug.UniqueArticleSlugAsync(db.Articles, request.Title, null, ct),
            AuthorId = user.UserId,
            AuthorName = user.DisplayName,
        };
        var error = await ApplyAsync(article, request, ct);
        if (error is not null) return error;

        await db.Articles.InsertOneAsync(article, cancellationToken: ct);
        return CreatedAtAction(nameof(ManageGet), new { id = article.Id }, article);
    }

    [HttpPut("manage/{id}")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    public async Task<ActionResult<Article>> Update(string id, ArticleRequest request, CancellationToken ct)
    {
        var owned = await FindOwnedAsync(id, requireEditable: true, ct);
        if (owned.Error is not null) return owned.Error;

        var error = await ApplyAsync(owned.Article!, request, ct);
        if (error is not null) return error;

        await db.Articles.ReplaceOneAsync(a => a.Id == id, owned.Article!, cancellationToken: ct);
        return Ok(owned.Article);
    }

    [HttpPost("manage/{id}/images")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    [RequestSizeLimit(ImageStorage.MaxBytes * MaxImages)]
    public async Task<ActionResult<Article>> UploadImages(string id, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        var owned = await FindOwnedAsync(id, requireEditable: true, ct);
        if (owned.Error is not null) return owned.Error;
        var article = owned.Article!;

        if (files.Count == 0) return BadRequest(new { error = "Choose at least one image." });
        if (article.Images.Count + files.Count > MaxImages)
            return BadRequest(new { error = $"An article can have at most {MaxImages} images." });

        foreach (var file in files)
        {
            var url = await images.SaveAsync(file, "articles", ct);
            if (url is null)
                return BadRequest(new { error = $"'{file.FileName}' must be a JPEG, PNG or WebP image under 5 MB." });

            article.Images.Add(new ArticleImage { Url = url, SortOrder = article.Images.Count });
        }

        article.UpdatedAt = DateTime.UtcNow;
        await db.Articles.ReplaceOneAsync(a => a.Id == id, article, cancellationToken: ct);
        return Ok(article);
    }

    [HttpDelete("manage/{id}/images/{imageId}")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    public async Task<ActionResult<Article>> DeleteImage(string id, string imageId, CancellationToken ct)
    {
        var owned = await FindOwnedAsync(id, requireEditable: true, ct);
        if (owned.Error is not null) return owned.Error;
        var article = owned.Article!;

        var image = article.Images.FirstOrDefault(i => i.Id == imageId);
        if (image is null) return NotFound();

        images.Delete(image.Url);
        article.Images.Remove(image);
        article.UpdatedAt = DateTime.UtcNow;
        await db.Articles.ReplaceOneAsync(a => a.Id == id, article, cancellationToken: ct);
        return Ok(article);
    }

    [HttpPost("manage/{id}/submit")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    public async Task<ActionResult<Article>> Submit(string id, CancellationToken ct)
    {
        var owned = await FindOwnedAsync(id, requireEditable: true, ct);
        if (owned.Error is not null) return owned.Error;

        return await SetStatusAsync(owned.Article!, ArticleStatus.InReview, ct);
    }

    [HttpPost("manage/{id}/publish")]
    [RequiresPermission(Permissions.ArticlesPublish)]
    public async Task<ActionResult<Article>> Publish(string id, CancellationToken ct)
    {
        var article = await db.Articles.Find(a => a.Id == id).FirstOrDefaultAsync(ct);
        if (article is null) return NotFound();
        article.PublishedAt ??= DateTime.UtcNow;
        return await SetStatusAsync(article, ArticleStatus.Published, ct);
    }

    [HttpPost("manage/{id}/unpublish")]
    [RequiresPermission(Permissions.ArticlesPublish)]
    public async Task<ActionResult<Article>> Unpublish(string id, CancellationToken ct)
    {
        var article = await db.Articles.Find(a => a.Id == id).FirstOrDefaultAsync(ct);
        if (article is null) return NotFound();
        return await SetStatusAsync(article, ArticleStatus.Draft, ct);
    }

    [HttpDelete("manage/{id}")]
    [RequiresPermission(Permissions.ArticlesWrite)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var owned = await FindOwnedAsync(id, requireEditable: true, ct);
        if (owned.Error is not null) return owned.Error;

        await db.Articles.DeleteOneAsync(a => a.Id == id, ct);
        return NoContent();
    }

    // ---------- helpers ----------

    private static readonly ProjectionDefinition<Article> PublicCardProjection =
        Builders<Article>.Projection.Exclude(a => a.Content)
            .Exclude(a => a.WeightKgPerUnit)
            .Exclude(a => a.CbmPerUnit);

    /// <summary>Supplier cost inputs stay hidden from buyers. They see the landed-cost quote instead.</summary>
    private static void StripCostInputs(Article article)
    {
        article.WeightKgPerUnit = 0;
        article.CbmPerUnit = 0;
    }

    private string CurrentUserId() => User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "";

    private async Task<bool> CanManageAllAsync(string userId, CancellationToken ct)
    {
        var profile = await access.GetProfileAsync(userId, ct);
        return profile?.Permissions.Contains(Permissions.ArticlesManageAll) == true;
    }

    /// <summary>
    /// Authors may only touch their own articles, and only while they are not published.
    /// Users with articles.manage_all can touch any article.
    /// </summary>
    private async Task<(Article? Article, ActionResult? Error)> FindOwnedAsync(string id, bool requireEditable, CancellationToken ct)
    {
        var article = await db.Articles.Find(a => a.Id == id).FirstOrDefaultAsync(ct);
        if (article is null) return (null, NotFound());

        var userId = CurrentUserId();
        var manageAll = await CanManageAllAsync(userId, ct);
        if (!manageAll && article.AuthorId != userId) return (null, Forbid());
        if (requireEditable && !manageAll && article.Status == ArticleStatus.Published)
            return (null, StatusCode(StatusCodes.Status409Conflict, new { error = "Published articles can only be changed by an editor." }));

        return (article, null);
    }

    private async Task<ActionResult?> ApplyAsync(Article article, ArticleRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return BadRequest(new { error = "Title is required." });
        if (request.WeightKgPerUnit < 0 || request.CbmPerUnit < 0 || request.SoldCount < 0
            || request.SeaRatePerCbmInr < 0 || request.AirRatePerKgInr < 0)
            return BadRequest(new { error = "Costs, weights and sold count cannot be negative." });

        var category = await db.Categories.Find(c => c.Id == request.CategoryId).FirstOrDefaultAsync(ct);
        if (category is null) return BadRequest(new { error = "Choose a valid category." });

        // Articles without tiers are plain pages. Articles with tiers are also sold on their page.
        var tiers = (request.PriceTiers ?? []).OrderBy(t => t.MinQuantity).ToList();
        if (tiers.Count > 0)
        {
            if (tiers[0].MinQuantity != 1) return BadRequest(new { error = "Price tiers must start at 1 piece." });
            if (tiers.Any(t => t.UnitPriceInr <= 0)) return BadRequest(new { error = "Every price tier needs a price above zero." });
            if (tiers.Select(t => t.MinQuantity).Distinct().Count() != tiers.Count)
                return BadRequest(new { error = "Price tiers must have different minimum quantities." });
        }

        article.Title = request.Title.Trim();
        article.Summary = request.Summary?.Trim() ?? "";
        article.Content = request.Content.Trim();
        article.CategoryId = category.Id;
        article.CategoryName = category.Name;
        article.CategorySlug = category.Slug;
        article.Tags = (request.Tags ?? []).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().ToList();
        article.PriceTiers = tiers.Select(t => new PriceTier { MinQuantity = t.MinQuantity, UnitPriceInr = decimal.Round(t.UnitPriceInr, 2) }).ToList();
        article.Attributes = (request.Attributes ?? []).Select(a => a.Trim()).Where(a => a.Length > 0).ToList();
        article.Faqs = (request.Faqs ?? [])
            .Where(f => !string.IsNullOrWhiteSpace(f.Question) && !string.IsNullOrWhiteSpace(f.Answer))
            .Select(f => new FaqItem { Question = f.Question.Trim(), Answer = f.Answer.Trim() })
            .ToList();
        article.SupplierName = request.SupplierName?.Trim() ?? "";
        article.SupplierLocation = request.SupplierLocation?.Trim() ?? "";
        article.HsCode = request.HsCode?.Trim() ?? "";
        article.WeightKgPerUnit = request.WeightKgPerUnit;
        article.CbmPerUnit = request.CbmPerUnit;
        article.SeaRatePerCbmInr = request.SeaRatePerCbmInr;
        article.AirRatePerKgInr = request.AirRatePerKgInr;
        article.SoldCount = request.SoldCount;
        article.UpdatedAt = DateTime.UtcNow;
        return null;
    }

    private async Task<ActionResult<Article>> SetStatusAsync(Article article, string status, CancellationToken ct)
    {
        article.Status = status;
        article.UpdatedAt = DateTime.UtcNow;
        if (status == ArticleStatus.Draft) article.PublishedAt = null;
        await db.Articles.ReplaceOneAsync(a => a.Id == article.Id, article, cancellationToken: ct);
        return Ok(article);
    }
}

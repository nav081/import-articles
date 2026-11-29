using System.Text.RegularExpressions;
using ImportArticles.Api.Domain;
using MongoDB.Driver;

namespace ImportArticles.Api.Services;

public static partial class Slug
{
    public static string From(string text)
    {
        var lower = text.Trim().ToLowerInvariant();
        var dashed = NonAlphaNumeric().Replace(lower, "-").Trim('-');
        return string.IsNullOrEmpty(dashed) ? Guid.NewGuid().ToString("N")[..8] : dashed;
    }

    /// <summary>Appends -2, -3 … until the slug is free among articles (ignoring the article being edited).</summary>
    public static async Task<string> UniqueArticleSlugAsync(IMongoCollection<Article> articles, string title, string? articleId, CancellationToken ct)
    {
        var baseSlug = From(title);
        var candidate = baseSlug;
        for (var counter = 2; ; counter++)
        {
            var clash = await articles.Find(a => a.Slug == candidate && a.Id != articleId).AnyAsync(ct);
            if (!clash) return candidate;
            candidate = $"{baseSlug}-{counter}";
        }
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphaNumeric();
}

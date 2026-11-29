using System.Xml.Linq;
using ImportArticles.Api.Contracts;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace ImportArticles.Api.Controllers;

[ApiController]
public class SiteController(AppDb db, IOptions<CompanyOptions> company, IOptions<FrontendOptions> frontend) : ControllerBase
{
    private static readonly string[] StaticPages = ["/", "/articles", "/sitemap"];

    [HttpGet("api/site/company")]
    public async Task<ActionResult<CompanyInfoDto>> Company(CancellationToken ct)
    {
        var c = company.Value;
        var rates = await db.LandedCostSettings.Find(s => s.Id == LandedCostSettings.LandedCostSettingsId).FirstOrDefaultAsync(ct);
        return Ok(new CompanyInfoDto(
            c.Name, c.Tagline, c.Address, c.Email, c.Phone, c.WhatsAppNumber,
            c.GstNumber, c.IecCode, c.CertificateTitle, c.CertificateNumber,
            c.CopyrightHolder, c.CopyrightYearFrom,
            rates?.InrPerCny ?? new LandedCostSettings().InrPerCny));
    }

    [HttpGet("api/site/sitemap")]
    public async Task<ActionResult<SitemapDto>> Sitemap(CancellationToken ct) => Ok(await BuildAsync(ct));

    [HttpGet("sitemap.xml")]
    public async Task<ContentResult> SitemapXml(CancellationToken ct)
    {
        var map = await BuildAsync(ct);
        var baseUrl = frontend.Value.BaseUrl.TrimEnd('/');
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = map.Pages.Concat(map.Articles).Select(e =>
            new XElement(ns + "url",
                new XElement(ns + "loc", baseUrl + e.Path),
                new XElement(ns + "lastmod", e.LastModified.ToString("yyyy-MM-dd"))));
        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement(ns + "urlset", urls));
        return Content(doc.ToString(), "application/xml");
    }

    private async Task<SitemapDto> BuildAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var pages = StaticPages.Select(p => new SitemapEntry(p, now)).ToList();

        var articles = await db.Articles.Find(a => a.Status == ArticleStatus.Published)
            .Project(a => new { a.Slug, a.UpdatedAt }).ToListAsync(ct);

        return new SitemapDto(
            pages,
            articles.Select(a => new SitemapEntry($"/articles/{a.Slug}", a.UpdatedAt)).ToList());
    }
}

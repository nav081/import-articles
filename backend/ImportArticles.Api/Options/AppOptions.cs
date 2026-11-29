namespace ImportArticles.Api.Options;

public class MongoOptions
{
    public string ConnectionString { get; set; } = "";
    public string Database { get; set; } = "import_articles";
}

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "import-articles";
    public string Audience { get; set; } = "import-articles-web";
    public int ExpiryMinutes { get; set; } = 720;
}

public class FrontendOptions
{
    public string BaseUrl { get; set; } = "http://localhost:4200";
}

public class SeedOptions
{
    public string AdminEmail { get; set; } = "";
    public string AdminPassword { get; set; } = "";
    /// <summary>Adds demo products and articles when the catalogue is empty. Intended for development only.</summary>
    public bool SampleContent { get; set; }
}

/// <summary>Footer and legal details shown on every page. Placeholders until the business details are confirmed.</summary>
public class CompanyOptions
{
    public string Name { get; set; } = "Your Company Name";
    public string Tagline { get; set; } = "Source products from China with door-to-door delivery to India.";
    public string Address { get; set; } = "Address line, City, State, PIN";
    public string Email { get; set; } = "info@example.com";
    public string Phone { get; set; } = "+91 00000 00000";
    public string WhatsAppNumber { get; set; } = "";
    public string GstNumber { get; set; } = "GST-PLACEHOLDER";
    public string IecCode { get; set; } = "IEC-PLACEHOLDER";
    public string CertificateTitle { get; set; } = "Certificate of Registration";
    public string CertificateNumber { get; set; } = "CERT-PLACEHOLDER";
    public string CopyrightHolder { get; set; } = "Your Company Name";
    public int CopyrightYearFrom { get; set; } = 2024;
}

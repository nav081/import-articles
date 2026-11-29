using System.Security.Cryptography;
using System.Text;
using ImportArticles.Api.Payments;
using ImportArticles.Api.Services;
using Xunit;

namespace ImportArticles.Tests;

public class RazorpaySignatureTests
{
    private const string Secret = "test_secret";

    [Fact]
    public void Accepts_signature_computed_over_order_and_payment_id()
    {
        var signature = Sign("order_1", "pay_1");
        Assert.True(RazorpaySignature.IsValid("order_1", "pay_1", signature, Secret));
    }

    [Fact]
    public void Rejects_signature_when_payment_id_is_tampered()
    {
        var signature = Sign("order_1", "pay_1");
        Assert.False(RazorpaySignature.IsValid("order_1", "pay_2", signature, Secret));
    }

    [Fact]
    public void Rejects_signature_made_with_a_different_secret()
    {
        var signature = Sign("order_1", "pay_1", "other_secret");
        Assert.False(RazorpaySignature.IsValid("order_1", "pay_1", signature, Secret));
    }

    [Fact]
    public void Rejects_missing_values()
    {
        Assert.False(RazorpaySignature.IsValid("order_1", "pay_1", "", Secret));
    }

    private static string Sign(string orderId, string paymentId, string secret = Secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexStringLower(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{orderId}|{paymentId}")));
    }
}

public class SlugTests
{
    [Fact]
    public void Converts_long_titles_into_lowercase_dashed_slugs()
    {
        Assert.Equal(
            "source-products-from-china-factory-prices-india-landed-cost",
            Slug.From("Source Products from China: Factory Prices & India Landed Cost"));
    }

    [Fact]
    public void Falls_back_to_a_random_slug_when_title_has_no_letters_or_digits()
    {
        var slug = Slug.From("!!! ???");
        Assert.Equal(8, slug.Length);
    }
}

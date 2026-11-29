using ImportArticles.Api.Domain;
using ImportArticles.Api.Payments;
using Xunit;

namespace ImportArticles.Tests;

public class PaymentCredentialTests
{
    [Fact]
    public void Stripe_needs_only_a_secret_key()
    {
        var gateway = new StripeGateway();

        Assert.False(gateway.HasCredentials(new PaymentSettings { Gateway = "stripe" }));
        Assert.True(gateway.HasCredentials(new PaymentSettings { Gateway = "stripe", SecretKey = "sk_test_x" }));
    }

    [Fact]
    public void Razorpay_needs_both_key_id_and_secret()
    {
        var gateway = new RazorpayGateway(new HttpClient());

        Assert.False(gateway.HasCredentials(new PaymentSettings { Gateway = "razorpay", PublicKey = "rzp_test_x" }));
        Assert.False(gateway.HasCredentials(new PaymentSettings { Gateway = "razorpay", SecretKey = "secret" }));
        Assert.True(gateway.HasCredentials(new PaymentSettings { Gateway = "razorpay", PublicKey = "rzp_test_x", SecretKey = "secret" }));
    }
}

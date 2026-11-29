using System.Security.Cryptography;
using ImportArticles.Api.Security;
using Xunit;

namespace ImportArticles.Tests;

public class SecretProtectorTests
{
    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Round_trips_and_never_stores_plaintext()
    {
        var protector = new SecretProtector(NewKey());

        var encrypted = protector.Protect("rzp_secret_123");

        Assert.DoesNotContain("rzp_secret_123", encrypted);
        Assert.Equal("rzp_secret_123", protector.Unprotect(encrypted));
    }

    [Fact]
    public void Same_plaintext_produces_different_ciphertext()
    {
        var protector = new SecretProtector(NewKey());

        Assert.NotEqual(protector.Protect("sk_test_x"), protector.Protect("sk_test_x"));
    }

    [Fact]
    public void Tampered_ciphertext_is_rejected()
    {
        var protector = new SecretProtector(NewKey());
        var encrypted = protector.Protect("client_secret");
        var chars = encrypted.ToCharArray();
        chars[^3] = chars[^3] == 'A' ? 'B' : 'A';

        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(new string(chars)));
    }

    [Fact]
    public void Ciphertext_from_another_key_is_rejected()
    {
        var encrypted = new SecretProtector(NewKey()).Protect("client_secret");

        Assert.ThrowsAny<CryptographicException>(() => new SecretProtector(NewKey()).Unprotect(encrypted));
    }

    [Fact]
    public void Key_must_be_a_base64_32_byte_value()
    {
        Assert.Throws<InvalidOperationException>(() => new SecretProtector(""));
        Assert.Throws<InvalidOperationException>(() => new SecretProtector(Convert.ToBase64String(new byte[16])));
    }
}

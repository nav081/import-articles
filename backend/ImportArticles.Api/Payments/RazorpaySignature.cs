using System.Security.Cryptography;
using System.Text;

namespace ImportArticles.Api.Payments;

public static class RazorpaySignature
{
    /// <summary>Razorpay signs "order_id|payment_id" with HMAC-SHA256 using the key secret.</summary>
    public static bool IsValid(string orderId, string paymentId, string signature, string keySecret)
    {
        if (string.IsNullOrEmpty(orderId) || string.IsNullOrEmpty(paymentId) || string.IsNullOrEmpty(signature))
            return false;

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(keySecret));
        var expected = Convert.ToHexStringLower(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{orderId}|{paymentId}")));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signature.ToLowerInvariant()));
    }
}

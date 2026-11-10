using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// The <c>security_code</c> sent with an invoice: the lower case hexadecimal MD5 of
/// <c>shopKey + shopId + currency + price + product + issuer_id + valid_days</c> concatenated with no separator, where
/// <c>product</c> and <c>issuer_id</c> are the base64 values exactly as sent.
/// </summary>
/// <remarks>
/// This formula comes from the open source reading of Telcell's API and MUST be confirmed against Telcell's official
/// merchant specification before any release; it is kept in this one class so a correction touches one place.
/// </remarks>
internal static class TelcellSecurityCode
{
    /// <summary>Computes the security code of an invoice.</summary>
    /// <param name="shopKey">The merchant shop key.</param>
    /// <param name="shopId">The merchant shop id, sent as <c>issuer</c>.</param>
    /// <param name="currency">The currency sent, the dram sign.</param>
    /// <param name="price">The price text exactly as sent.</param>
    /// <param name="productBase64">The base64 description exactly as sent.</param>
    /// <param name="issuerIdBase64">The base64 order number exactly as sent.</param>
    /// <param name="validDays">The validity in days exactly as sent.</param>
    /// <returns>The 32 character lower case hexadecimal digest.</returns>
    public static string Compute(
        string shopKey,
        string shopId,
        string currency,
        string price,
        string productBase64,
        string issuerIdBase64,
        string validDays)
    {
        var text = string.Concat(shopKey, shopId, currency, price, productBase64, issuerIdBase64, validDays);
        return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }
}

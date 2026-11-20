using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;

/// <summary>
/// The keys the plugin writes to the host's data store. The order number is arbitrary text and a
/// store key allows only letters, digits and a few marks, so a key carries a digest of the number instead of the number
/// itself, behind a prefix that tells the two kinds of entry apart.
/// </summary>
internal static class TelcellStoreKeys
{
    /// <summary>The prefix of the key of a payment that was started and is not confirmed yet.</summary>
    private const string OrderPrefix = "telcell:order:";

    /// <summary>The prefix of the key of a payment Telcell confirmed.</summary>
    private const string PaidPrefix = "telcell:paid:";

    /// <summary>Builds the key of a payment that was started and is not confirmed yet.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The key, always within the store's 200 character limit.</returns>
    public static string Order(string orderNumber)
    {
        return OrderPrefix + Digest(orderNumber);
    }

    /// <summary>Builds the key of a payment Telcell confirmed.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The key, always within the store's 200 character limit.</returns>
    public static string Paid(string orderNumber)
    {
        return PaidPrefix + Digest(orderNumber);
    }

    /// <summary>Hashes an order number to the hexadecimal text a key may hold.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The SHA-256 digest of the number, in upper case hexadecimal.</returns>
    private static string Digest(string orderNumber)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(orderNumber)));
    }
}

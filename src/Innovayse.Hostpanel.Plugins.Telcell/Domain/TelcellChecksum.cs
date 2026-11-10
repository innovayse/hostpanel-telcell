using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// The <c>checksum</c> Telcell signs a payment callback with: the upper case hexadecimal MD5 of
/// <c>shopKey+shopId+buyer+currency+sum+description+valid_days+issuer_id</c> joined with a literal <c>+</c>, followed by
/// <c>+info</c> when the callback carries <c>info</c>. Every value is hashed exactly as received.
/// </summary>
/// <remarks>
/// This formula comes from the open source reading of Telcell's API and MUST be confirmed against Telcell's official
/// merchant specification before any release; it is kept in this one class so a correction touches one place.
/// MD5 is weak, but it is the algorithm the API prescribes; the shop key is part of the hashed text, so the checksum is
/// a keyed digest only as long as the key stays secret.
/// </remarks>
internal static class TelcellChecksum
{
    /// <summary>Length of an MD5 digest in bytes.</summary>
    private const int DigestLength = 16;

    /// <summary>The separator Telcell puts between the hashed values.</summary>
    private const char Separator = '+';

    /// <summary>Computes the checksum for a callback.</summary>
    /// <param name="shopKey">The merchant shop key.</param>
    /// <param name="shopId">The merchant shop id.</param>
    /// <param name="buyer">The received <c>buyer</c>.</param>
    /// <param name="currency">The received <c>currency</c>.</param>
    /// <param name="sum">The received <c>sum</c>, never re-formatted.</param>
    /// <param name="description">The received <c>description</c>.</param>
    /// <param name="validDays">The received <c>valid_days</c>.</param>
    /// <param name="issuerId">The received <c>issuer_id</c>, still base64 encoded.</param>
    /// <param name="info">The received <c>info</c>, or <see langword="null"/> when the callback has none.</param>
    /// <returns>The 16-byte digest.</returns>
    public static byte[] Compute(
        string shopKey,
        string shopId,
        string buyer,
        string currency,
        string sum,
        string description,
        string validDays,
        string issuerId,
        string? info)
    {
        var parts = new List<string> { shopKey, shopId, buyer, currency, sum, description, validDays, issuerId };
        if (!string.IsNullOrEmpty(info))
        {
            parts.Add(info);
        }

        return MD5.HashData(Encoding.UTF8.GetBytes(string.Join(Separator, parts)));
    }

    /// <summary>Formats a digest the way Telcell sends it: upper case hexadecimal.</summary>
    /// <param name="digest">The digest from <see cref="Compute"/>.</param>
    /// <returns>The 32 character text.</returns>
    public static string ToWire(byte[] digest)
    {
        ArgumentNullException.ThrowIfNull(digest);
        return Convert.ToHexString(digest);
    }

    /// <summary>Tells whether a received checksum matches the one computed from the received fields.</summary>
    /// <param name="received">The <c>checksum</c> text, hexadecimal in either case.</param>
    /// <param name="expected">The digest from <see cref="Compute"/>.</param>
    /// <returns><see langword="true"/> when they are equal; <see langword="false"/> for a malformed or different value.</returns>
    public static bool Matches(string? received, byte[] expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (received is null || received.Length != DigestLength * 2)
        {
            return false;
        }

        byte[] actual;
        try
        {
            actual = Convert.FromHexString(received);
        }
        catch (FormatException)
        {
            return false;
        }

        // Constant time: a mismatch must not reveal how many leading bytes were right.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}

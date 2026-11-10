using System.Text;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// The base64 wrapping Telcell uses for the free text fields <c>product</c> and <c>issuer_id</c>: standard base64 of the
/// UTF-8 bytes, with padding. To be confirmed against Telcell's official merchant specification before a release.
/// </summary>
internal static class TelcellBase64
{
    /// <summary>Encodes a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The base64 of its UTF-8 bytes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static string Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Decodes a received base64 value into text.</summary>
    /// <param name="value">The received value; may be <see langword="null"/>.</param>
    /// <param name="text">The decoded text when the value is valid base64 of valid UTF-8 and not blank.</param>
    /// <returns><see langword="true"/> when the value decoded.</returns>
    public static bool TryDecode(string? value, out string text)
    {
        text = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var buffer = new byte[value.Length];
        if (!Convert.TryFromBase64String(value, buffer, out var written))
        {
            return false;
        }

        try
        {
            // Strict decoding: a value that is not valid UTF-8 is refused instead of turned into replacement characters.
            text = new UTF8Encoding(false, true).GetString(buffer, 0, written);
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            text = string.Empty;
            return false;
        }

        return true;
    }
}

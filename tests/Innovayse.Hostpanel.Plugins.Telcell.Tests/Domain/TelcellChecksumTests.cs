using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Domain;

/// <summary>Tests for <see cref="TelcellChecksum"/>.</summary>
public class TelcellChecksumTests
{
    /// <summary>Computes the digest of the standard callback, with or without <c>info</c>.</summary>
    /// <param name="info">The optional <c>info</c> value.</param>
    /// <returns>The digest.</returns>
    private static byte[] Standard(string? info = null)
    {
        return TelcellChecksum.Compute(
            TelcellTestData.ShopKey,
            TelcellTestData.ShopId,
            TelcellTestData.Buyer,
            TelcellFormFields.DramSign,
            TelcellTestData.Sum,
            TelcellTestData.DescriptionBase64,
            "1",
            TelcellTestData.OrderNumberBase64,
            info);
    }

    /// <summary>
    /// Golden vector, computed outside the plugin: the upper case MD5 of the plus-joined values
    /// <c>test-shop-key+10001+37400000001+&#x58F;+1500.00+SW52b2ljZSAjNw==+1+SU5WNy0xNzYyMjU3NjAw</c>.
    /// </summary>
    [Fact]
    public void Compute_MatchesTheGoldenVector()
    {
        Assert.Equal("C4D0576736A4258AAB419F179EDAB250", TelcellChecksum.ToWire(Standard()));
    }

    /// <summary>Golden vector with <c>info</c>: the same text followed by <c>+extra</c>.</summary>
    [Fact]
    public void Compute_AppendsInfoWhenPresent()
    {
        Assert.Equal("E77D4BCA892429FE854BD60EA98D4D81", TelcellChecksum.ToWire(Standard("extra")));
    }

    /// <summary>An empty <c>info</c> is the same as none, so the separator is not added for a blank field.</summary>
    [Fact]
    public void Compute_TreatsEmptyInfoAsAbsent()
    {
        Assert.Equal(Standard(), Standard(string.Empty));
    }

    /// <summary>The received checksum may be written in either letter case.</summary>
    /// <param name="upper">Whether the hex text is upper case.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Matches_IgnoresHexLetterCase(bool upper)
    {
        var digest = Standard();
        var text = TelcellChecksum.ToWire(digest);

        Assert.True(TelcellChecksum.Matches(upper ? text : text.ToLowerInvariant(), digest));
    }

    /// <summary>A wrong, short, long, non-hex or missing value never matches and never throws.</summary>
    /// <param name="received">The received text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("C4D0576736A4258AAB419F179EDAB25")]
    [InlineData("C4D0576736A4258AAB419F179EDAB2500")]
    [InlineData("Z4D0576736A4258AAB419F179EDAB250")]
    [InlineData("C4D0576736A4258AAB419F179EDAB251")]
    public void Matches_RefusesWrongOrMalformedValues(string? received)
    {
        Assert.False(TelcellChecksum.Matches(received, Standard()));
    }

    /// <summary>Changing any one input changes the digest, so every field is covered.</summary>
    [Fact]
    public void Compute_ChangesWhenAnyInputChanges()
    {
        var baseline = Standard();
        var variants = new[]
        {
            TelcellChecksum.Compute("x", "10001", "37400000001", TelcellFormFields.DramSign, "1500.00", "SW52b2ljZSAjNw==", "1", "SU5WNy0xNzYyMjU3NjAw", null),
            TelcellChecksum.Compute("test-shop-key", "x", "37400000001", TelcellFormFields.DramSign, "1500.00", "SW52b2ljZSAjNw==", "1", "SU5WNy0xNzYyMjU3NjAw", null),
            TelcellChecksum.Compute("test-shop-key", "10001", "x", TelcellFormFields.DramSign, "1500.00", "SW52b2ljZSAjNw==", "1", "SU5WNy0xNzYyMjU3NjAw", null),
            TelcellChecksum.Compute("test-shop-key", "10001", "37400000001", "x", "1500.00", "SW52b2ljZSAjNw==", "1", "SU5WNy0xNzYyMjU3NjAw", null),
            TelcellChecksum.Compute("test-shop-key", "10001", "37400000001", TelcellFormFields.DramSign, "1500", "SW52b2ljZSAjNw==", "1", "SU5WNy0xNzYyMjU3NjAw", null),
            TelcellChecksum.Compute("test-shop-key", "10001", "37400000001", TelcellFormFields.DramSign, "1500.00", "x", "1", "SU5WNy0xNzYyMjU3NjAw", null),
            TelcellChecksum.Compute("test-shop-key", "10001", "37400000001", TelcellFormFields.DramSign, "1500.00", "SW52b2ljZSAjNw==", "2", "SU5WNy0xNzYyMjU3NjAw", null),
            TelcellChecksum.Compute("test-shop-key", "10001", "37400000001", TelcellFormFields.DramSign, "1500.00", "SW52b2ljZSAjNw==", "1", "x", null),
        };

        Assert.All(variants, variant => Assert.NotEqual(baseline, variant));
    }
}

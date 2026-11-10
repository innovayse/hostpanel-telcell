using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Domain;

/// <summary>Tests for <see cref="TelcellBase64"/>.</summary>
public class TelcellBase64Tests
{
    /// <summary>Encoding matches values computed outside the plugin.</summary>
    [Fact]
    public void Encode_MatchesKnownValues()
    {
        Assert.Equal(TelcellTestData.OrderNumberBase64, TelcellBase64.Encode(TelcellTestData.OrderNumber));
        Assert.Equal(TelcellTestData.DescriptionBase64, TelcellBase64.Encode(TelcellTestData.Description));
    }

    /// <summary>Armenian text survives a round trip through UTF-8 base64.</summary>
    [Fact]
    public void TryDecode_RoundTripsUnicode()
    {
        Assert.True(TelcellBase64.TryDecode(TelcellBase64.Encode("Հաշիվ 7"), out var text));
        Assert.Equal("Հաշիվ 7", text);
    }

    /// <summary>Blank, non-base64 and non-UTF-8 values are refused and never throw.</summary>
    /// <param name="value">The received value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not base64!")]
    [InlineData("/w==")]
    [InlineData("ICA=")]
    public void TryDecode_RefusesInvalidValues(string? value)
    {
        Assert.False(TelcellBase64.TryDecode(value, out var text));
        Assert.Equal(string.Empty, text);
    }
}

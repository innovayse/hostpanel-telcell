using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Domain;

/// <summary>Tests for <see cref="TelcellSecurityCode"/>.</summary>
public class TelcellSecurityCodeTests
{
    /// <summary>
    /// Golden vector, computed outside the plugin: the lower case MD5 of
    /// <c>test-shop-key10001&#x58F;1500.00SW52b2ljZSAjNw==SU5WNy0xNzYyMjU3NjAw1</c>.
    /// </summary>
    [Fact]
    public void Compute_MatchesTheGoldenVector()
    {
        var code = TelcellSecurityCode.Compute(
            TelcellTestData.ShopKey,
            TelcellTestData.ShopId,
            TelcellFormFields.DramSign,
            TelcellTestData.Sum,
            TelcellTestData.DescriptionBase64,
            TelcellTestData.OrderNumberBase64,
            "1");

        Assert.Equal("3857f5adaba66f9fa42b7daa2bef25ef", code);
    }

    /// <summary>The currency is hashed as the UTF-8 dram sign, so the ISO code gives a different code.</summary>
    [Fact]
    public void Compute_HashesTheDramSignNotTheIsoCode()
    {
        var sign = TelcellSecurityCode.Compute("k", "1", TelcellFormFields.DramSign, "1.00", "cA==", "aQ==", "1");
        var iso = TelcellSecurityCode.Compute("k", "1", TelcellFormFields.DramIsoCode, "1.00", "cA==", "aQ==", "1");

        Assert.NotEqual(sign, iso);
    }
}

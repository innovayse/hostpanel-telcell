using Innovayse.Hostpanel.Plugins.Telcell.Domain;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Domain;

/// <summary>Tests for <see cref="TelcellInvoiceUrl"/>.</summary>
public class TelcellInvoiceUrlTests
{
    /// <summary>Test mode picks the test form, otherwise the production one; both are https on Telcell's host.</summary>
    [Fact]
    public void For_PicksTheAddressByMode()
    {
        Assert.Equal("https://telcellmoney.am/invoices", TelcellInvoiceUrl.For(false));
        Assert.Equal("https://telcellmoney.am/proto_test2/invoices", TelcellInvoiceUrl.For(true));
        Assert.All(
            new[] { TelcellInvoiceUrl.Production, TelcellInvoiceUrl.Test },
            url => Assert.Equal("telcellmoney.am", new Uri(url).Host));
    }
}

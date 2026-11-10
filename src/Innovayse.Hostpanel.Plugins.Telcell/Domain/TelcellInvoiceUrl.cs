namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// The addresses of Telcell's invoice form. They are fixed in code and chosen by the test mode setting only, so no
/// setting can send a payer to a host that is not Telcell's. To be confirmed against Telcell's official merchant
/// specification before a release.
/// </summary>
internal static class TelcellInvoiceUrl
{
    /// <summary>The production invoice form.</summary>
    public const string Production = "https://telcellmoney.am/invoices";

    /// <summary>The test invoice form.</summary>
    public const string Test = "https://telcellmoney.am/proto_test2/invoices";

    /// <summary>Picks the address for a mode.</summary>
    /// <param name="testMode"><see langword="true"/> for the test environment.</param>
    /// <returns>The invoice form address.</returns>
    public static string For(bool testMode)
    {
        return testMode ? Test : Production;
    }
}

namespace Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Configuration;

/// <summary>
/// Keys of the plugin's admin-configured settings, matching the <c>key</c> values declared in
/// <c>plugin.json</c> (which stays literal: it is data read by the plugin loader, not compiled C#).
/// </summary>
internal static class TelcellConfigKeys
{
    /// <summary>Key for the merchant shop id, sent as <c>issuer</c>.</summary>
    public const string ShopId = "SHOP_ID";

    /// <summary>Key for the merchant shop key that signs invoices and verifies callbacks.</summary>
    public const string ShopKey = "SHOP_KEY";

    /// <summary>Key for how many days an invoice stays payable.</summary>
    public const string ValidDays = "VALID_DAYS";

    /// <summary>Key for the default payment page language.</summary>
    public const string Language = "LANGUAGE";

    /// <summary>Key for the switch that sends payers to Telcell's test environment.</summary>
    public const string TestMode = "TEST_MODE";
}

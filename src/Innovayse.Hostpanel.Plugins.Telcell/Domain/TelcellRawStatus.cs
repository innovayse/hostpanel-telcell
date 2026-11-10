namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// The raw status words the plugin reports to the host in <c>GatewayPaymentStatus.RawStatus</c>. The plugin sends no status
/// query, so these name what the plugin itself remembers, never something Telcell said.
/// </summary>
internal static class TelcellRawStatus
{
    /// <summary>A verified callback was recorded for the order.</summary>
    public const string Paid = "paid";

    /// <summary>The order was started here and no verified callback has been recorded.</summary>
    public const string Registered = "registered";

    /// <summary>The plugin does not know the order, for example after a restart.</summary>
    public const string Unknown = "unknown";
}

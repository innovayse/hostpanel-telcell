namespace Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

/// <summary>What the plugin decided about one callback Telcell sent. Values start at 1; 0 is not a verdict.</summary>
public enum TelcellCallbackVerdict
{
    /// <summary>A payment callback whose checksum, currency, order and amount all verified. Answer <c>OK</c>.</summary>
    PaymentConfirmed = 1,

    /// <summary>The callback was refused for any reason. Answer anything but <c>OK</c>.</summary>
    Rejected = 2,
}

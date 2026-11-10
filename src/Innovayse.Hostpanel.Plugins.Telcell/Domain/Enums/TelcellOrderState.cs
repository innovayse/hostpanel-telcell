namespace Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

/// <summary>The lifecycle of one payment the plugin has started. Values start at 1; 0 is not a state.</summary>
internal enum TelcellOrderState
{
    /// <summary>The payer was sent to Telcell; no verified callback has arrived yet.</summary>
    Registered = 1,

    /// <summary>Telcell reported the payment and its checksum was verified.</summary>
    Paid = 2,
}

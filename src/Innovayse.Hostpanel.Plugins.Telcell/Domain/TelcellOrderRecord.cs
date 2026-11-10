using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>What the plugin remembers about one payment it started. Nothing in it identifies the payer.</summary>
/// <param name="OrderNumber">The merchant order number sent base64 encoded as <c>issuer_id</c>; the key of the record.</param>
/// <param name="AmountMinor">The amount the payer was asked to pay, in minor units.</param>
/// <param name="State">Whether Telcell has confirmed the payment.</param>
/// <param name="CreatedAt">When the payment was started.</param>
internal sealed record TelcellOrderRecord(
    string OrderNumber,
    long AmountMinor,
    TelcellOrderState State,
    DateTimeOffset CreatedAt);

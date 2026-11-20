namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// What the plugin keeps in the host's data store about a payment it started and Telcell has not confirmed yet: the
/// amount the payer was asked to pay, which the callback is compared with. Once Telcell confirms the payment the record
/// is replaced by a <see cref="TelcellPaidRecord"/>. Nothing in it identifies the payer.
/// </summary>
/// <param name="OrderNumber">The merchant order number sent base64 encoded as <c>issuer_id</c>.</param>
/// <param name="AmountMinor">The amount the payer was asked to pay, in minor units.</param>
internal sealed record TelcellOrderRecord(string OrderNumber, long AmountMinor);

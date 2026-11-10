namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// What the plugin keeps in the host's data store about a payment Telcell confirmed. The payer's wallet is left out on
/// purpose: it identifies a person and nothing reads it back.
/// </summary>
/// <param name="OrderNumber">The merchant order number, decoded from <c>issuer_id</c>.</param>
/// <param name="AmountMinor">The amount Telcell confirmed, in minor units.</param>
internal sealed record TelcellPaidRecord(string OrderNumber, long AmountMinor);

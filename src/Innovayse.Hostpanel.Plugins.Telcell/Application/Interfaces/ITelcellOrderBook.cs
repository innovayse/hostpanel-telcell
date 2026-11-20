using Innovayse.Hostpanel.Plugins.Telcell.Domain;

namespace Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;

/// <summary>
/// The durable record of the payments the plugin started and Telcell has not confirmed yet, kept in the host's data store
/// so the callbacks Telcell sends later are checked against the amount that was asked, whichever instance of the host
/// answers them and whether or not the host restarted in between.
/// </summary>
internal interface ITelcellOrderBook
{
    /// <summary>
    /// Records a payment that is about to be handed to Telcell. Starting the same unpaid order again replaces the
    /// record, so a payer can retry with a new amount.
    /// </summary>
    /// <param name="orderNumber">The order number sent base64 encoded as <c>issuer_id</c>.</param>
    /// <param name="amountMinor">The amount asked for, in minor units.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the record is saved.</returns>
    Task RegisterAsync(string orderNumber, long amountMinor, CancellationToken ct);

    /// <summary>Looks an order up.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The record, or <see langword="null"/> when the plugin never started the order, it was confirmed already, or its
    /// record has expired.
    /// </returns>
    Task<TelcellOrderRecord?> FindAsync(string orderNumber, CancellationToken ct);

    /// <summary>
    /// Drops the record of an order once Telcell confirmed it: the paid ledger holds the amount from then on, so the
    /// store keeps one entry per payment and not two.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the record is gone.</returns>
    Task ForgetAsync(string orderNumber, CancellationToken ct);
}

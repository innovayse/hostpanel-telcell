using Innovayse.Hostpanel.Plugins.Telcell.Domain;

namespace Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;

/// <summary>
/// The memory of payments the plugin started, so the callback Telcell sends later can be checked against what was
/// asked and the host's status poll can be answered.
/// </summary>
internal interface ITelcellOrderBook
{
    /// <summary>Records a payment that is about to be handed to Telcell. Starting the same unpaid order again replaces it.</summary>
    /// <param name="orderNumber">The order number sent base64 encoded as <c>issuer_id</c>.</param>
    /// <param name="amountMinor">The amount asked for, in minor units.</param>
    /// <exception cref="InvalidOperationException">The order is already paid.</exception>
    void Register(string orderNumber, long amountMinor);

    /// <summary>Looks an order up.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The record, or <see langword="null"/> when the plugin never started it or has forgotten it.</returns>
    TelcellOrderRecord? Find(string orderNumber);

    /// <summary>
    /// Records that an order is paid, whether or not this instance started it. Called after the durable ledger accepted
    /// the callback, so the status poll answered by this instance sees it without a store (the SDK gives a status call
    /// none). An existing record keeps its start time.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="amountMinor">The amount Telcell reported, in minor units.</param>
    void MarkPaid(string orderNumber, long amountMinor);
}

using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;

/// <summary>
/// The durable record of the payments Telcell reported, kept in the host's data store so a restart forgets nothing and
/// every instance of the host sees the same payments. Bound to one callback call, because the SDK hands a plugin its
/// store only on a call.
/// </summary>
internal interface ITelcellPaidLedger
{
    /// <summary>Looks up the payment recorded for an order.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or <see langword="null"/> when no payment was recorded.</returns>
    Task<TelcellPaidRecord?> FindAsync(string orderNumber, CancellationToken ct);

    /// <summary>
    /// Records a payment. Idempotent for the same amount, because Telcell repeats a callback it did not see acknowledged
    /// and its callback carries no transaction id to tell two payments apart.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="amountMinor">The amount Telcell reports, in minor units.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see cref="TelcellRecordOutcome.Recorded"/> when this call wrote the payment,
    /// <see cref="TelcellRecordOutcome.AlreadyRecorded"/> when it was already recorded with exactly this amount, and
    /// <see cref="TelcellRecordOutcome.Refused"/> when it was already recorded with another amount.
    /// </returns>
    Task<TelcellRecordOutcome> RecordPaidAsync(string orderNumber, long amountMinor, CancellationToken ct);
}

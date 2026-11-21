using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;

/// <summary>
/// The paid-order ledger over the host's plugin data store (<see cref="IPluginStore"/>). One key per order, so two
/// instances of the host and a restart all read the same payments.
/// </summary>
/// <remarks>
/// A host whose store is an <see cref="IPluginStoreAdvanced"/> records an order with one conditional write, so two
/// callbacks for one order at the same instant cannot both record it: exactly one gets the write. A host without that
/// capability gets a read and then a write, which two simultaneous callbacks could both pass; Telcell pays an invoice
/// once and repeats the same callback, and the host rejects a second payment for a paid invoice. Entries are never
/// removed, because the plugin cannot tell which orders are old.
/// </remarks>
internal sealed class TelcellPaidLedger : ITelcellPaidLedger
{
    /// <summary>The host's plugin data store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the ledger.</summary>
    /// <param name="store">The plugin's data store.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public TelcellPaidLedger(IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<TelcellPaidRecord?> FindAsync(string orderNumber, CancellationToken ct)
    {
        var stored = await _store.GetAsync(TelcellStoreKeys.Paid(orderNumber), ct);
        return stored is null ? null : TelcellStoreCodec.Read<TelcellPaidRecord>(stored);
    }

    /// <inheritdoc/>
    public async Task<TelcellRecordOutcome> RecordPaidAsync(string orderNumber, long amountMinor, CancellationToken ct)
    {
        var key = TelcellStoreKeys.Paid(orderNumber);
        var record = new TelcellPaidRecord(orderNumber, amountMinor);
        if (await TryClaimAsync(key, TelcellStoreCodec.Write(record), ct))
        {
            return TelcellRecordOutcome.Recorded;
        }

        var existing = await FindAsync(orderNumber, ct);
        return existing is not null && existing.AmountMinor == amountMinor
            ? TelcellRecordOutcome.AlreadyRecorded
            : TelcellRecordOutcome.Refused;
    }

    /// <summary>
    /// Writes a value only when the key is absent: one atomic conditional write when the store supports it, and a read
    /// followed by a write when it does not.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <param name="value">The serialized record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when this call wrote the value; <see langword="false"/> when the key existed.
    /// </returns>
    private async Task<bool> TryClaimAsync(string key, string value, CancellationToken ct)
    {
        if (_store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, value, null, ct);
        }

        if (await _store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await _store.SetAsync(key, value, ct);
        return true;
    }
}

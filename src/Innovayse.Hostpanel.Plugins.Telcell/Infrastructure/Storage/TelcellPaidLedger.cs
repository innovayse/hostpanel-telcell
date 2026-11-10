using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;

/// <summary>
/// The paid-order ledger over the host's plugin data store (<see cref="IPluginStore"/>). One key per order, so two
/// instances of the host and a restart all read the same payments.
/// </summary>
/// <remarks>
/// The store has no compare-and-set, so a read and a write are two steps. Two callbacks with different amounts for one
/// order arriving at the same instant could both pass the read; Telcell pays an invoice once and repeats the same
/// callback, so the window is not reachable in practice, and the host rejects a second payment for a paid invoice.
/// Entries are never removed: the store has no listing, so the plugin cannot tell which orders are old.
/// </remarks>
internal sealed class TelcellPaidLedger : ITelcellPaidLedger
{
    /// <summary>The prefix of every key the ledger writes; the rest is a digest of the order number.</summary>
    private const string KeyPrefix = "telcell:paid:";

    /// <summary>The host's store for the call the ledger is bound to.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the ledger.</summary>
    /// <param name="store">The call's data store.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public TelcellPaidLedger(IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<TelcellPaidRecord?> FindAsync(string orderNumber, CancellationToken ct)
    {
        var stored = await _store.GetAsync(KeyFor(orderNumber), ct);
        return stored is null ? null : Read(stored);
    }

    /// <inheritdoc/>
    public async Task<bool> TryRecordPaidAsync(string orderNumber, long amountMinor, CancellationToken ct)
    {
        var key = KeyFor(orderNumber);
        var stored = await _store.GetAsync(key, ct);
        if (stored is not null)
        {
            var existing = Read(stored);
            return existing is not null && existing.AmountMinor == amountMinor;
        }

        var record = new TelcellPaidRecord(orderNumber, amountMinor);
        await _store.SetAsync(key, JsonSerializer.Serialize(record), ct);
        return true;
    }

    /// <summary>
    /// Builds the store key of an order. The order number is arbitrary text and a key allows only letters, digits and a
    /// few marks, so the key carries a digest of it instead of the number itself.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The key, always within the store's 200 character limit.</returns>
    private static string KeyFor(string orderNumber)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(orderNumber));
        return KeyPrefix + Convert.ToHexString(digest);
    }

    /// <summary>Reads a stored record.</summary>
    /// <param name="stored">The stored text.</param>
    /// <returns>The record, or <see langword="null"/> when the text is not a record this plugin wrote.</returns>
    private static TelcellPaidRecord? Read(string stored)
    {
        try
        {
            return JsonSerializer.Deserialize<TelcellPaidRecord>(stored);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

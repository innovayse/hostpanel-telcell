using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;

namespace Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;

/// <summary>
/// The record of started payments over the host's plugin data store (<see cref="IPluginStore"/>). One key per order, so
/// two instances of the host and a restart all see the amount that was asked.
/// </summary>
/// <remarks>
/// A host whose store is an <see cref="IPluginStoreAdvanced"/> removes a record after <see cref="Retention"/>, so
/// payments the payer abandoned do not fill the store's key quota. A host without that capability keeps an abandoned
/// record until the order is started again or confirmed; the store has no listing to clean it from.
/// </remarks>
internal sealed class TelcellOrderBook : ITelcellOrderBook
{
    /// <summary>
    /// How long a record is kept when the store can expire values: the store's longest time to live, 30 days, which is
    /// also the longest invoice validity an operator can set, so a record outlives the invoice it belongs to.
    /// </summary>
    public static readonly TimeSpan Retention = PluginStoreLimits.MaxTimeToLive;

    /// <summary>The host's plugin data store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the book.</summary>
    /// <param name="store">The plugin's data store.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public TelcellOrderBook(IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <inheritdoc/>
    public async Task RegisterAsync(string orderNumber, long amountMinor, CancellationToken ct)
    {
        var key = TelcellStoreKeys.Order(orderNumber);
        var value = TelcellStoreCodec.Write(new TelcellOrderRecord(orderNumber, amountMinor));
        if (_store is IPluginStoreAdvanced advanced)
        {
            await advanced.SetAsync(key, value, Retention, ct);
            return;
        }

        await _store.SetAsync(key, value, ct);
    }

    /// <inheritdoc/>
    public async Task<TelcellOrderRecord?> FindAsync(string orderNumber, CancellationToken ct)
    {
        var stored = await _store.GetAsync(TelcellStoreKeys.Order(orderNumber), ct);
        return stored is null ? null : TelcellStoreCodec.Read<TelcellOrderRecord>(stored);
    }

    /// <inheritdoc/>
    public async Task ForgetAsync(string orderNumber, CancellationToken ct)
    {
        await _store.RemoveAsync(TelcellStoreKeys.Order(orderNumber), ct);
    }
}

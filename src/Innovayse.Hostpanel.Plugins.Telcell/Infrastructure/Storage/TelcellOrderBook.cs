using Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;

/// <summary>
/// The in-process memory of payments the plugin started, so the callback Telcell sends later can be checked against
/// what was asked and the host's status poll can be answered.
/// </summary>
/// <remarks>
/// Memory only: a host restart forgets what it holds, and a second host instance does not see the first one's. It is
/// not the record of what was paid: that is the ledger in the host's data store (<see cref="TelcellPaidLedger"/>),
/// which the callback writes. This book is only the start-time expectation (the amount asked for) and the cache the
/// status poll reads, because the SDK hands a plugin its store only on a routed call (<c>PluginCall.Store</c>), not in
/// <c>CreatePaymentAsync</c> or <c>GetStatusAsync</c>. See the readme.
/// </remarks>
internal sealed class TelcellOrderBook : ITelcellOrderBook
{
    /// <summary>How long a record is kept; longer than the longest invoice validity an operator is expected to set.</summary>
    private static readonly TimeSpan Retention = TimeSpan.FromDays(45);

    /// <summary>Guards <see cref="_orders"/>: every change is a read, a decision and a write.</summary>
    private readonly object _gate = new();

    /// <summary>The records by order number.</summary>
    private readonly Dictionary<string, TelcellOrderRecord> _orders = new(StringComparer.Ordinal);

    /// <summary>The clock; replaceable so tests control time.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes an empty book.</summary>
    /// <param name="time">The clock used to stamp and expire records.</param>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> is <see langword="null"/>.</exception>
    public TelcellOrderBook(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
    }

    /// <inheritdoc/>
    public void Register(string orderNumber, long amountMinor)
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            Purge(now);
            if (_orders.TryGetValue(orderNumber, out var existing) && existing.State == TelcellOrderState.Paid)
            {
                throw new InvalidOperationException($"Telcell order '{orderNumber}' is already paid.");
            }

            _orders[orderNumber] = new TelcellOrderRecord(orderNumber, amountMinor, TelcellOrderState.Registered, now);
        }
    }

    /// <inheritdoc/>
    public TelcellOrderRecord? Find(string orderNumber)
    {
        lock (_gate)
        {
            return _orders.GetValueOrDefault(orderNumber);
        }
    }

    /// <inheritdoc/>
    public void MarkPaid(string orderNumber, long amountMinor)
    {
        lock (_gate)
        {
            var startedAt = _orders.TryGetValue(orderNumber, out var existing) ? existing.CreatedAt : _time.GetUtcNow();
            _orders[orderNumber] = new TelcellOrderRecord(orderNumber, amountMinor, TelcellOrderState.Paid, startedAt);
        }
    }

    /// <summary>Drops records older than <see cref="Retention"/>; called with the gate held.</summary>
    /// <param name="now">The current time.</param>
    private void Purge(DateTimeOffset now)
    {
        var expired = _orders.Where(pair => now - pair.Value.CreatedAt > Retention).Select(pair => pair.Key).ToList();
        foreach (var key in expired)
        {
            _orders.Remove(key);
        }
    }
}

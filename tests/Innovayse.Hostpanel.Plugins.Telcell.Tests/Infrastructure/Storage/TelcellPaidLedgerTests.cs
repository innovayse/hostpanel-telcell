using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Infrastructure.Storage;

/// <summary>Tests for <see cref="TelcellPaidLedger"/> over a fake host data store.</summary>
public class TelcellPaidLedgerTests
{
    /// <summary>An order nobody paid is not found.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task FindAsync_ReturnsNothingForAnUnknownOrder()
    {
        var ledger = new TelcellPaidLedger(new FakePluginStore());

        Assert.Null(await ledger.FindAsync("A", CancellationToken.None));
    }

    /// <summary>A recorded payment is found again with its order number and amount.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task RecordPaidAsync_RecordsTheConfirmation()
    {
        var ledger = new TelcellPaidLedger(new FakePluginStore());

        Assert.Equal(TelcellRecordOutcome.Recorded, await ledger.RecordPaidAsync("A", 100, CancellationToken.None));

        var record = await ledger.FindAsync("A", CancellationToken.None);
        Assert.Equal("A", record!.OrderNumber);
        Assert.Equal(100, record.AmountMinor);
    }

    /// <summary>The same amount records again (a repeated callback); another amount does not and the first stays.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task RecordPaidAsync_IsIdempotentOnlyForTheSameAmount()
    {
        var ledger = new TelcellPaidLedger(new FakePluginStore());
        await ledger.RecordPaidAsync("A", 100, CancellationToken.None);

        Assert.Equal(
            TelcellRecordOutcome.AlreadyRecorded,
            await ledger.RecordPaidAsync("A", 100, CancellationToken.None));
        Assert.Equal(TelcellRecordOutcome.Refused, await ledger.RecordPaidAsync("A", 99, CancellationToken.None));
        Assert.Equal(100, (await ledger.FindAsync("A", CancellationToken.None))!.AmountMinor);
    }

    /// <summary>Two ledgers over one store see each other's records, which is what survives a restart.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task FindAsync_SeesARecordWrittenByAnotherLedgerOverTheSameStore()
    {
        var store = new FakePluginStore();
        await new TelcellPaidLedger(store).RecordPaidAsync("A", 100, CancellationToken.None);

        Assert.NotNull(await new TelcellPaidLedger(store).FindAsync("A", CancellationToken.None));
    }

    /// <summary>
    /// Whatever the order number holds, the key is within the store's rules (the fake applies the real key rule), and two
    /// numbers never share a key.
    /// </summary>
    /// <param name="orderNumber">An order number with characters a store key does not allow.</param>
    /// <returns>A task that completes when the records have been checked.</returns>
    [Theory]
    [InlineData("INV 7/2026 #1")]
    [InlineData("Ö-ordér")]
    [InlineData("a:b;c,d")]
    public async Task RecordPaidAsync_ProducesAValidKeyForAnyOrderNumber(string orderNumber)
    {
        var store = new FakePluginStore();
        var ledger = new TelcellPaidLedger(store);

        Assert.Equal(
            TelcellRecordOutcome.Recorded,
            await ledger.RecordPaidAsync(orderNumber, 100, CancellationToken.None));
        Assert.Equal(
            TelcellRecordOutcome.Recorded,
            await ledger.RecordPaidAsync(orderNumber + "x", 100, CancellationToken.None));

        Assert.Equal(2, store.Values.Count);
        Assert.NotNull(await ledger.FindAsync(orderNumber, CancellationToken.None));
    }

    /// <summary>A stored value that is not a record this plugin wrote is never read as a payment.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task RecordPaidAsync_DoesNotAcceptAnUnreadableStoredValue()
    {
        var store = new FakePluginStore();
        var ledger = new TelcellPaidLedger(store);
        await ledger.RecordPaidAsync("A", 100, CancellationToken.None);
        var key = store.Values.Keys.Single();
        await store.SetAsync(key, "not json", CancellationToken.None);

        Assert.Null(await ledger.FindAsync("A", CancellationToken.None));
        Assert.Equal(TelcellRecordOutcome.Refused, await ledger.RecordPaidAsync("A", 100, CancellationToken.None));
    }

    /// <summary>A store with the conditional write records the order with it, and the answers stay the same.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task RecordPaidAsync_UsesTheConditionalWriteWhenTheStoreHasIt()
    {
        var store = new FakeAdvancedPluginStore();
        var ledger = new TelcellPaidLedger(store);

        Assert.Equal(TelcellRecordOutcome.Recorded, await ledger.RecordPaidAsync("A", 100, CancellationToken.None));
        Assert.Equal(
            TelcellRecordOutcome.AlreadyRecorded,
            await ledger.RecordPaidAsync("A", 100, CancellationToken.None));
        Assert.Equal(TelcellRecordOutcome.Refused, await ledger.RecordPaidAsync("A", 99, CancellationToken.None));

        Assert.Equal(3, store.ConditionalWrites);
        Assert.Equal(100, (await ledger.FindAsync("A", CancellationToken.None))!.AmountMinor);
    }

    /// <summary>Two different amounts for one order at the same time: exactly one of them is recorded.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task RecordPaidAsync_RecordsExactlyOneOfTwoConcurrentAmounts()
    {
        var store = new FakeAdvancedPluginStore();

        var results = await Task.WhenAll(
            new TelcellPaidLedger(store).RecordPaidAsync("A", 100, CancellationToken.None),
            new TelcellPaidLedger(store).RecordPaidAsync("A", 99, CancellationToken.None));

        Assert.Single(results, outcome => outcome == TelcellRecordOutcome.Recorded);
    }

    /// <summary>The ledger needs a store.</summary>
    [Fact]
    public void Constructor_RefusesANullStore()
    {
        Assert.Throws<ArgumentNullException>(() => new TelcellPaidLedger(null!));
    }
}

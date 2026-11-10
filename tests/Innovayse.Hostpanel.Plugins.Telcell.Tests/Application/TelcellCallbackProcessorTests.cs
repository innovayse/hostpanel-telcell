using Innovayse.Hostpanel.Plugins.Telcell.Application;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Application;

/// <summary>Tests for <see cref="TelcellCallbackProcessor"/>: the checksum-verified payment callback.</summary>
public class TelcellCallbackProcessorTests
{
    /// <summary>Builds a processor over a book that already holds the standard unpaid order and a fresh store.</summary>
    /// <param name="book">Receives the book so the test can inspect it.</param>
    /// <param name="store">Receives the store the ledger writes to.</param>
    /// <returns>The processor.</returns>
    private static TelcellCallbackProcessor Create(out TelcellOrderBook book, out FakePluginStore store)
    {
        book = TelcellTestData.Book();
        book.Register(TelcellTestData.OrderNumber, TelcellTestData.AmountMinor);
        store = new FakePluginStore();
        return new TelcellCallbackProcessor(
            book, new TelcellPaidLedger(store), TelcellTestData.ShopId, TelcellTestData.ShopKey);
    }

    /// <summary>Builds a processor over the standard unpaid order when the test needs neither the book nor the store.</summary>
    /// <returns>The processor.</returns>
    private static TelcellCallbackProcessor Create()
    {
        return Create(out _, out _);
    }

    /// <summary>Runs one callback to completion.</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="form">The fields.</param>
    /// <returns>The result.</returns>
    private static Task<TelcellCallbackResult> Run(TelcellCallbackProcessor processor, IReadOnlyDictionary<string, string> form)
    {
        return processor.ProcessAsync(form, CancellationToken.None);
    }

    /// <summary>A correctly signed callback records the order paid in the store and is answered OK.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_AcceptsAValidChecksumAndRecordsThePayment()
    {
        var processor = Create(out var book, out var store);

        var result = await Run(processor, TelcellTestData.CallbackForm());

        Assert.Equal(TelcellCallbackVerdict.PaymentConfirmed, result.Verdict);
        Assert.Equal("OK", result.ResponseBody);
        Assert.Single(store.Values);
        Assert.Equal(TelcellOrderState.Paid, TelcellTestData.StateOf(book, TelcellTestData.OrderNumber));
    }

    /// <summary>A callback carrying <c>info</c> is verified with it in the checksum and accepted.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_AcceptsAValidChecksumThatCoversInfo()
    {
        var processor = Create();

        var result = await Run(processor, TelcellTestData.CallbackForm(info: "extra"));

        Assert.Equal(TelcellCallbackVerdict.PaymentConfirmed, result.Verdict);
    }

    /// <summary>Dropping <c>info</c> from a callback signed with it breaks the checksum.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_RefusesARemovedInfo()
    {
        var processor = Create(out _, out var store);
        var form = TelcellTestData.CallbackForm(info: "extra");
        form.Remove(TelcellFormFields.Info);

        Assert.Equal(TelcellCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
        Assert.Empty(store.Values);
    }

    /// <summary>The store holds the order number and amount, and never the payer's wallet or the shop key.</summary>
    /// <returns>A task that completes when the stored value has been checked.</returns>
    [Fact]
    public async Task Callback_StoresNoPayerAndNoKey()
    {
        var processor = Create(out _, out var store);

        await Run(processor, TelcellTestData.CallbackForm());

        var stored = Assert.Single(store.Values).Value;
        Assert.Contains(TelcellTestData.OrderNumber, stored);
        Assert.DoesNotContain(TelcellTestData.Buyer, stored);
        Assert.DoesNotContain(TelcellTestData.ShopKey, stored);
    }

    /// <summary>A checksum made with another shop key is refused and nothing is recorded.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_RefusesABadChecksum()
    {
        var processor = Create(out var book, out var store);

        var result = await Run(processor, TelcellTestData.CallbackForm(shopKey: "attacker-guess"));

        Assert.Equal(TelcellCallbackVerdict.Rejected, result.Verdict);
        Assert.NotEqual("OK", result.ResponseBody);
        Assert.Equal(TelcellOrderState.Registered, TelcellTestData.StateOf(book, TelcellTestData.OrderNumber));
        Assert.Empty(store.Values);
    }

    /// <summary>Changing the sum after signing breaks the checksum and the callback is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_RefusesATamperedSum()
    {
        var processor = Create(out _, out var store);
        var form = TelcellTestData.CallbackForm();
        form[TelcellFormFields.Sum] = "1.00";

        Assert.Equal(TelcellCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
        Assert.Empty(store.Values);
    }

    /// <summary>A validly signed callback for a different sum than the order asked is still refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_RefusesAValidlySignedWrongSum()
    {
        var processor = Create(out var book, out var store);

        var result = await Run(processor, TelcellTestData.CallbackForm(sum: "1.00"));

        Assert.Equal(TelcellCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(TelcellOrderState.Registered, TelcellTestData.StateOf(book, TelcellTestData.OrderNumber));
        Assert.Empty(store.Values);
    }

    /// <summary>
    /// A validly signed callback for an order this instance never started is accepted and recorded, because another
    /// instance, or this one before a restart, may have started it; the checksum is what makes it Telcell's word.
    /// </summary>
    /// <returns>A task that completes when the record has been checked.</returns>
    [Fact]
    public async Task Callback_RecordsAnUnknownOrderOnItsChecksum()
    {
        var processor = Create(out var book, out var store);

        var result = await Run(processor, TelcellTestData.CallbackForm(orderNumber: "STARTED-ELSEWHERE"));

        Assert.Equal(TelcellCallbackVerdict.PaymentConfirmed, result.Verdict);
        Assert.Single(store.Values);
        Assert.Equal(TelcellOrderState.Paid, TelcellTestData.StateOf(book, "STARTED-ELSEWHERE"));
    }

    /// <summary>Telcell repeating the same callback is answered OK again and changes nothing.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_IsIdempotentForADuplicate()
    {
        var processor = Create(out _, out var store);
        await Run(processor, TelcellTestData.CallbackForm());
        var before = store.Values.Single().Value;

        var retry = await Run(processor, TelcellTestData.CallbackForm());

        Assert.Equal(TelcellCallbackVerdict.PaymentConfirmed, retry.Verdict);
        Assert.Equal(before, store.Values.Single().Value);
    }

    /// <summary>
    /// A signed callback with another sum for an order already recorded is refused, also by an instance that never
    /// started the order: the ledger, not the memory, decides.
    /// </summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_RefusesAnotherSumForARecordedOrder()
    {
        var first = Create(out _, out var store);
        await Run(first, TelcellTestData.CallbackForm());
        var restarted = new TelcellCallbackProcessor(
            TelcellTestData.Book(), new TelcellPaidLedger(store), TelcellTestData.ShopId, TelcellTestData.ShopKey);

        var other = await Run(restarted, TelcellTestData.CallbackForm(sum: "2000.00"));
        var retry = await Run(restarted, TelcellTestData.CallbackForm());

        Assert.Equal(TelcellCallbackVerdict.Rejected, other.Verdict);
        Assert.Equal(TelcellCallbackVerdict.PaymentConfirmed, retry.Verdict);
    }

    /// <summary>Each required field is needed; dropping any one is refused.</summary>
    /// <param name="field">The field to drop.</param>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Theory]
    [InlineData(TelcellFormFields.Buyer)]
    [InlineData(TelcellFormFields.Currency)]
    [InlineData(TelcellFormFields.Sum)]
    [InlineData(TelcellFormFields.Description)]
    [InlineData(TelcellFormFields.ValidDays)]
    [InlineData(TelcellFormFields.IssuerId)]
    [InlineData(TelcellFormFields.Checksum)]
    public async Task Callback_RefusesAMissingField(string field)
    {
        var processor = Create();
        var form = TelcellTestData.CallbackForm();
        form.Remove(field);

        Assert.Equal(TelcellCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
    }

    /// <summary>A signed callback in a currency other than the dram is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_RefusesAnotherCurrency()
    {
        var processor = Create(out _, out var store);
        var form = TelcellTestData.CallbackForm();
        form[TelcellFormFields.Currency] = "USD";
        form[TelcellFormFields.Checksum] = Resign(form);

        Assert.Equal(TelcellCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
        Assert.Empty(store.Values);
    }

    /// <summary>A signed callback naming the dram by its ISO code is accepted like the sign.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_AcceptsTheIsoCodeOfTheDram()
    {
        var processor = Create();
        var form = TelcellTestData.CallbackForm();
        form[TelcellFormFields.Currency] = TelcellFormFields.DramIsoCode;
        form[TelcellFormFields.Checksum] = Resign(form);

        Assert.Equal(TelcellCallbackVerdict.PaymentConfirmed, (await Run(processor, form)).Verdict);
    }

    /// <summary>A signed callback whose <c>issuer_id</c> is not base64 text is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Callback_RefusesAnIssuerIdThatIsNotBase64()
    {
        var processor = Create(out _, out var store);
        var form = TelcellTestData.CallbackForm();
        form[TelcellFormFields.IssuerId] = "not base64!";
        form[TelcellFormFields.Checksum] = Resign(form);

        Assert.Equal(TelcellCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
        Assert.Empty(store.Values);
    }

    /// <summary>A rejection reason never contains the shop key or the received checksum.</summary>
    /// <returns>A task that completes when the reason has been checked.</returns>
    [Fact]
    public async Task Rejection_ReasonDoesNotLeakSecrets()
    {
        var processor = Create();
        var form = TelcellTestData.CallbackForm(shopKey: "x");

        var result = await Run(processor, form);

        Assert.DoesNotContain(TelcellTestData.ShopKey, result.Reason);
        Assert.DoesNotContain(form[TelcellFormFields.Checksum], result.Reason);
    }

    /// <summary>Signs a changed form again with the real shop key, so a test reaches the checks after the checksum.</summary>
    /// <param name="form">The fields.</param>
    /// <returns>The checksum text.</returns>
    private static string Resign(IReadOnlyDictionary<string, string> form)
    {
        var digest = TelcellChecksum.Compute(
            TelcellTestData.ShopKey,
            TelcellTestData.ShopId,
            form[TelcellFormFields.Buyer],
            form[TelcellFormFields.Currency],
            form[TelcellFormFields.Sum],
            form[TelcellFormFields.Description],
            form[TelcellFormFields.ValidDays],
            form[TelcellFormFields.IssuerId],
            form.GetValueOrDefault(TelcellFormFields.Info));
        return TelcellChecksum.ToWire(digest);
    }
}

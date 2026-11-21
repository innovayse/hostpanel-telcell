using Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Telcell.Application;

/// <summary>
/// Decides what to answer Telcell's server-to-server payment callback to the plugin's <c>/result</c> address. Decision
/// logic over a form dictionary: no HTTP types, so the entry point that receives the call only has to pass the form
/// fields in and write the body back.
/// </summary>
/// <remarks>
/// What decides "paid" is the durable ledger (<see cref="ITelcellPaidLedger"/>), which every instance and every restart
/// shares. The order book (<see cref="ITelcellOrderBook"/>) holds the amount asked for, also in the host's data store, so
/// the amount comparison runs on every instance. An order with no record (started before the plugin kept records, or
/// whose record expired) is judged on the ledger and on Telcell's checksum alone: the checksum is what makes the
/// callback Telcell's word, and refusing a payment Telcell already took helps nobody.
/// </remarks>
internal sealed class TelcellCallbackProcessor
{
    /// <summary>The currency texts accepted in a callback: the dram sign the invoice was sent with, or its ISO code.</summary>
    private static readonly string[] AcceptedCurrencies = [TelcellFormFields.DramSign, TelcellFormFields.DramIsoCode];

    /// <summary>The payments the plugin started and Telcell has not confirmed yet: the amount asked for.</summary>
    private readonly ITelcellOrderBook _orders;

    /// <summary>The durable record of reported payments.</summary>
    private readonly ITelcellPaidLedger _ledger;

    /// <summary>The merchant shop id every checksum covers.</summary>
    private readonly string _shopId;

    /// <summary>The merchant shop key the checksum is verified with.</summary>
    private readonly string _shopKey;

    /// <summary>Initializes the processor.</summary>
    /// <param name="orders">The payments the plugin started and Telcell has not confirmed yet.</param>
    /// <param name="ledger">The durable record of reported payments.</param>
    /// <param name="shopId">The configured shop id.</param>
    /// <param name="shopKey">The configured shop key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="orders"/> or <paramref name="ledger"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="shopId"/> or <paramref name="shopKey"/> is empty.</exception>
    public TelcellCallbackProcessor(ITelcellOrderBook orders, ITelcellPaidLedger ledger, string shopId, string shopKey)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentException.ThrowIfNullOrWhiteSpace(shopId);
        ArgumentException.ThrowIfNullOrWhiteSpace(shopKey);

        _orders = orders;
        _ledger = ledger;
        _shopId = shopId;
        _shopKey = shopKey;
    }

    /// <summary>
    /// Handles one callback. The checksum is verified first, before the order is looked at, so a forged callback learns
    /// nothing about which order numbers exist.
    /// </summary>
    /// <param name="form">The decoded form fields Telcell posted, by name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict and the body to answer with. Never throws for bad input.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    public async Task<TelcellCallbackResult> ProcessAsync(IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);

        var buyer = Read(form, TelcellFormFields.Buyer);
        var currency = Read(form, TelcellFormFields.Currency);
        var sum = Read(form, TelcellFormFields.Sum);
        var description = Read(form, TelcellFormFields.Description);
        var validDays = Read(form, TelcellFormFields.ValidDays);
        var issuerId = Read(form, TelcellFormFields.IssuerId);
        var checksum = Read(form, TelcellFormFields.Checksum);
        var info = Read(form, TelcellFormFields.Info);
        if (buyer is null || currency is null || sum is null || description is null
            || validDays is null || issuerId is null || checksum is null)
        {
            return TelcellCallbackResult.Reject("callback is missing a required field");
        }

        var expected = TelcellChecksum.Compute(_shopKey, _shopId, buyer, currency, sum, description, validDays, issuerId, info);
        if (!TelcellChecksum.Matches(checksum, expected))
        {
            return TelcellCallbackResult.Reject("callback checksum does not match");
        }

        if (!AcceptedCurrencies.Contains(currency, StringComparer.Ordinal))
        {
            return TelcellCallbackResult.Reject("callback currency is not the Armenian dram");
        }

        if (!TelcellBase64.TryDecode(issuerId, out var orderNumber))
        {
            return TelcellCallbackResult.Reject("callback order number is not valid base64 text");
        }

        if (!TelcellAmount.TryParseMinor(sum, TelcellPaymentGateway.ArmenianDram, out var amountMinor))
        {
            return TelcellCallbackResult.Reject("callback sum is not a valid amount");
        }

        // A validly signed underpayment of an order the plugin started is still refused.
        var order = await _orders.FindAsync(orderNumber, ct);
        if (order is not null && order.AmountMinor != amountMinor)
        {
            return TelcellCallbackResult.Reject("callback sum differs from the order");
        }

        var outcome = await _ledger.RecordPaidAsync(orderNumber, amountMinor, ct);
        if (outcome == TelcellRecordOutcome.Refused)
        {
            return TelcellCallbackResult.Reject("callback does not match the payment already recorded");
        }

        await _orders.ForgetAsync(orderNumber, ct);

        // Only the call that wrote the payment names the order, so the host is asked to read it once, not per repeat.
        return TelcellCallbackResult.Accept(
            TelcellCallbackVerdict.PaymentConfirmed,
            outcome == TelcellRecordOutcome.Recorded ? orderNumber : null);
    }

    /// <summary>Reads a field, treating a missing or blank value as absent.</summary>
    /// <param name="form">The callback fields.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or <see langword="null"/> when absent or blank.</returns>
    private static string? Read(IReadOnlyDictionary<string, string> form, string name)
    {
        return form.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }
}

using System.Globalization;
using System.Text;
using Innovayse.Hostpanel.Plugins.Telcell.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Telcell.Application;

/// <summary>
/// Telcell Wallet gateway plugin. The payer is sent to Telcell's invoice form; Telcell then posts the payment result
/// to the plugin's <c>/result</c> callback and the plugin verifies it with <see cref="HandleAsync"/>. Configured from
/// the admin Integrations page via <c>integration:telcell:*</c> settings.
/// </summary>
public sealed class TelcellPaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "telcell";

    /// <summary>The one currency Telcell settles in: Armenian dram, ISO 4217 numeric.</summary>
    public const string ArmenianDram = "051";

    /// <summary>The validity in days used when the setting is empty.</summary>
    public const int DefaultValidDays = 1;

    /// <summary>The shortest validity accepted, in days.</summary>
    public const int MinValidDays = 1;

    /// <summary>The longest validity accepted, in days; a guard, not a documented Telcell limit.</summary>
    public const int MaxValidDays = 30;

    /// <summary>The longest order number accepted; a guard, not a documented Telcell limit.</summary>
    private const int MaxOrderNumberLength = 64;

    /// <summary>The longest description sent; a guard, not a documented Telcell limit.</summary>
    private const int MaxDescriptionLength = 255;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<TelcellPaymentGateway> _logger;

    /// <summary>The payments started and not confirmed yet, in the host's data store.</summary>
    private readonly ITelcellOrderBook _orders;

    /// <summary>The payments Telcell reported, in the host's data store.</summary>
    private readonly ITelcellPaidLedger _ledger;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="store">The plugin's own data store, which the host provides to a plugin that asks for it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public TelcellPaymentGateway(IConfiguration configuration, ILogger<TelcellPaymentGateway> logger, IPluginStore store)
        : base(PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(store);

        _logger = logger;
        _orders = new TelcellOrderBook(store);
        _ledger = new TelcellPaidLedger(store);
    }

    /// <inheritdoc/>
    public string CurrencyCode => ArmenianDram;

    /// <inheritdoc/>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var form = BuildFormPost(instruction);
        if (await _ledger.FindAsync(instruction.OrderNumber, ct) is not null)
        {
            throw new InvalidOperationException($"Telcell order '{instruction.OrderNumber}' is already paid.");
        }

        await _orders.RegisterAsync(instruction.OrderNumber, instruction.AmountMinor, ct);

        // Telcell has no order registration call: the order number we send is the only identifier both sides share. The
        // form is posted to the same address the session names, as the SDK asks of a form post session.
        return new PaymentSession(instruction.OrderNumber, form.Action, form);
    }

    /// <summary>Builds the invoice form for a payment without registering it.</summary>
    /// <param name="instruction">The payment to start.</param>
    /// <returns>The form post: Telcell's address and the invoice fields, signed with the security code.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The order number is blank or too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is zero or negative.</exception>
    /// <exception cref="InvalidOperationException">A required setting is missing, or a setting holds an invalid value.</exception>
    internal PaymentFormPost BuildFormPost(PaymentInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.OrderNumber);
        if (instruction.OrderNumber.Length > MaxOrderNumberLength)
        {
            throw new ArgumentException($"The order number is longer than {MaxOrderNumberLength} characters.", nameof(instruction));
        }

        var shopId = Require(TelcellConfigKeys.ShopId);
        var shopKey = Require(TelcellConfigKeys.ShopKey);
        var validDays = ReadValidDays().ToString(CultureInfo.InvariantCulture);
        var language = TelcellLanguageCodes.FromIso(instruction.Language)
            ?? TelcellLanguageCodes.FromWire(GetConfig(TelcellConfigKeys.Language))
            ?? TelcellLanguage.Armenian;

        var price = TelcellAmount.ToWire(instruction.AmountMinor, ArmenianDram);
        var product = TelcellBase64.Encode(CleanDescription(instruction.Description, instruction.OrderNumber));
        var issuerId = TelcellBase64.Encode(instruction.OrderNumber);
        var securityCode = TelcellSecurityCode.Compute(
            shopKey, shopId, TelcellFormFields.DramSign, price, product, issuerId, validDays);

        var fields = new List<KeyValuePair<string, string>>
        {
            new(TelcellFormFields.Issuer, shopId),
            new(TelcellFormFields.Action, TelcellFormFields.PostInvoiceAction),
            new(TelcellFormFields.Currency, TelcellFormFields.DramSign),
            new(TelcellFormFields.Price, price),
            new(TelcellFormFields.Product, product),
            new(TelcellFormFields.IssuerId, issuerId),
            new(TelcellFormFields.ValidDays, validDays),
            new(TelcellFormFields.Language, TelcellLanguageCodes.ToWire(language)),
            new(TelcellFormFields.SecurityCode, securityCode),
        };

        return new PaymentFormPost(TelcellInvoiceUrl.For(ReadTestMode()), fields);
    }

    /// <summary>
    /// Answers one request the host forwards from the callback address declared under <c>api.callbacks</c> in
    /// <c>plugin.json</c>: Telcell's payment result. The host authenticates nothing for a callback, so the answer rests
    /// on the form fields and the checksum alone (see <see cref="TelcellCallbackProcessor"/>). The reply is the plain
    /// text Telcell waits for, <c>OK</c> or a refusal, with HTTP 200.
    /// </summary>
    /// <param name="call">The callback call: the posted form is its body.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A raw plain-text reply; a problem (403) only for a call that is not a callback.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="call"/> is <see langword="null"/>.</exception>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        // The manifest declares no client or admin route, so such a call is not one the plugin expects.
        if (call.Area != PluginArea.Callback)
        {
            return PluginReply.Problem(403, "telcell_callback_only");
        }

        var form = TelcellFormBody.Parse(call.Body.Span);
        var result = await HandleCallbackAsync(form, ct);
        if (result.OrderNumber is not null)
        {
            await RequestOrderReadAsync(call.Host, result.OrderNumber, ct);
        }

        return PluginReply.Raw(200, Encoding.UTF8.GetBytes(result.ResponseBody), "text/plain; charset=utf-8");
    }

    /// <summary>
    /// Tells the host that a payment was just recorded for an order, when the host can take the hint, so the host reads
    /// the order now instead of at its next poll. The callback settles nothing: the host reads the status itself and
    /// decides. A host without the capability is not asked, and a failed request is logged and never changes the answer
    /// Telcell waits for, because the payment is already recorded.
    /// </summary>
    /// <param name="host">The host facts of the callback call.</param>
    /// <param name="orderNumber">The order number of the payment recorded by this callback.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the request was made, refused or skipped.</returns>
    private async Task RequestOrderReadAsync(IPluginHostApi host, string orderNumber, CancellationToken ct)
    {
        if (host is not IPluginHostPaymentApi paymentHost)
        {
            return;
        }

        try
        {
            await paymentHost.RequestOrderReadAsync(orderNumber, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Only the exception type is logged: the host's message is not ours to repeat.
            _logger.LogWarning(
                "Telcell order {OrderNumber} is recorded, but the host could not be asked to read it: {Error}.",
                orderNumber,
                exception.GetType().Name);
        }
    }

    /// <summary>Verifies and decides Telcell's callback over already decoded form fields.</summary>
    /// <param name="form">The decoded form fields Telcell posted, by name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict and the plain-text body to answer with.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    internal async Task<TelcellCallbackResult> HandleCallbackAsync(IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);

        var shopId = GetConfig(TelcellConfigKeys.ShopId);
        var shopKey = GetConfig(TelcellConfigKeys.ShopKey);
        if (string.IsNullOrWhiteSpace(shopId) || string.IsNullOrWhiteSpace(shopKey))
        {
            _logger.LogError("Telcell callback refused: {Id} and {Key} settings are not both configured.", TelcellConfigKeys.ShopId, TelcellConfigKeys.ShopKey);
            return TelcellCallbackResult.Reject("plugin is not configured");
        }

        var processor = new TelcellCallbackProcessor(_orders, _ledger, shopId, shopKey);
        var result = await processor.ProcessAsync(form, ct);
        if (result.Verdict == TelcellCallbackVerdict.Rejected)
        {
            // The reason is a fixed phrase; the form values are never logged because they include the checksum and the payer.
            _logger.LogWarning("Telcell callback refused: {Reason}.", result.Reason);
        }

        return result;
    }

    /// <inheritdoc/>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        // The plugin makes no status query, so the answer is only what a verified callback recorded in the host's data
        // store, which every instance and every restart shares. An order with no recorded payment is Pending, never
        // Declined: a missing callback says nothing about the payer's attempt. The callback carries no Telcell
        // reference, so a paid status has no transaction id.
        var paid = await _ledger.FindAsync(gatewayOrderId, ct);
        if (paid is not null)
        {
            return new GatewayPaymentStatus(
                GatewayPaymentState.Paid, null, TelcellRawStatus.Paid, paid.AmountMinor, ArmenianDram);
        }

        var order = await _orders.FindAsync(gatewayOrderId, ct);
        return new GatewayPaymentStatus(
            GatewayPaymentState.Pending, null, order is null ? TelcellRawStatus.Unknown : TelcellRawStatus.Registered);
    }

    /// <summary>
    /// Refund under the host's stable refund id. The merchant API this plugin follows has no refund call, and so no
    /// idempotency key to pass <see cref="RefundInstruction.RefundId"/> to: nothing is sent and nothing can be repeated.
    /// </summary>
    /// <param name="instruction">The order, the amount and the host's refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Never returns normally.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">Always: refunds are not supported.</exception>
    public Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        throw new NotSupportedException(
            "The Telcell Wallet plugin does not support refunds. Refund the payer through the Telcell merchant cabinet or Telcell support.");
    }

    /// <summary>Reads a required integration setting.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or blank.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Telcell: '{key}' setting is required.")
            : value;
    }

    /// <summary>Reads the invoice validity: <see cref="DefaultValidDays"/> when empty, otherwise a whole number in range.</summary>
    /// <returns>The validity in days.</returns>
    /// <exception cref="InvalidOperationException">The setting is not a whole number between the limits.</exception>
    private int ReadValidDays()
    {
        var configured = GetConfig(TelcellConfigKeys.ValidDays)?.Trim();
        if (string.IsNullOrEmpty(configured))
        {
            return DefaultValidDays;
        }

        if (int.TryParse(configured, NumberStyles.None, CultureInfo.InvariantCulture, out var days)
            && days is >= MinValidDays and <= MaxValidDays)
        {
            return days;
        }

        throw new InvalidOperationException(
            $"Telcell: '{TelcellConfigKeys.ValidDays}' setting must be a whole number from {MinValidDays} to {MaxValidDays}.");
    }

    /// <summary>Reads the test mode switch; anything but a true value means production.</summary>
    /// <returns><see langword="true"/> when payers go to Telcell's test environment.</returns>
    private bool ReadTestMode()
    {
        return bool.TryParse(GetConfig(TelcellConfigKeys.TestMode)?.Trim(), out var testMode) && testMode;
    }

    /// <summary>Makes the description safe to send: no control characters, bounded length, never empty.</summary>
    /// <param name="description">The host's description, possibly <see langword="null"/>.</param>
    /// <param name="fallback">The text used when the description is blank.</param>
    /// <returns>The text to send base64 encoded as <c>product</c>.</returns>
    private static string CleanDescription(string? description, string fallback)
    {
        var builder = new StringBuilder();
        foreach (var character in description ?? string.Empty)
        {
            builder.Append(char.IsControl(character) ? ' ' : character);
        }

        var text = builder.ToString().Trim();
        if (text.Length == 0)
        {
            text = fallback;
        }

        if (text.Length <= MaxDescriptionLength)
        {
            return text;
        }

        // A cut between the two halves of a surrogate pair would leave a lone half, which is not valid text; step
        // back so the whole character is dropped instead.
        var end = char.IsHighSurrogate(text[MaxDescriptionLength - 1]) ? MaxDescriptionLength - 1 : MaxDescriptionLength;
        return text[..end];
    }
}

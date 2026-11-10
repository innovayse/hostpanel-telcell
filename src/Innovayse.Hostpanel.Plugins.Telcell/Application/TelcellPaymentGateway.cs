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

    /// <summary>
    /// The book shared by every instance in the process. The host may build the plugin more than once, and the
    /// callback must see the payment the start call registered, so the memory cannot belong to one instance.
    /// </summary>
    private static readonly TelcellOrderBook SharedBook = new(TimeProvider.System);

    /// <summary>Structured logger.</summary>
    private readonly ILogger<TelcellPaymentGateway> _logger;

    /// <summary>The payments started and reported so far.</summary>
    private readonly ITelcellOrderBook _orders;

    /// <summary>Initializes the gateway; called by the plugin resolver via ActivatorUtilities.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    public TelcellPaymentGateway(IConfiguration configuration, ILogger<TelcellPaymentGateway> logger)
        : this(configuration, logger, SharedBook)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit order book. Internal on purpose, so the activator only
    /// ever sees the public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="orders">The order book to use instead of the process-wide one.</param>
    internal TelcellPaymentGateway(IConfiguration configuration, ILogger<TelcellPaymentGateway> logger, ITelcellOrderBook orders)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _orders = orders;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ArmenianDram;

    /// <inheritdoc/>
    public Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var form = BuildRedirectForm(instruction);
        _orders.Register(instruction.OrderNumber, instruction.AmountMinor);

        // Telcell has no order registration call: the order number we send is the only identifier both sides share.
        return Task.FromResult(new PaymentSession(instruction.OrderNumber, form.ToQueryUrl()));
    }

    /// <summary>Builds the invoice form for a payment without registering it.</summary>
    /// <param name="instruction">The payment to start.</param>
    /// <returns>The form: Telcell's address and the invoice fields, signed with the security code.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The order number is blank or too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is zero or negative.</exception>
    /// <exception cref="InvalidOperationException">A required setting is missing, or a setting holds an invalid value.</exception>
    public TelcellRedirectForm BuildRedirectForm(PaymentInstruction instruction)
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

        var price = TelcellAmount.ToWire(instruction.AmountMinor);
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

        return new TelcellRedirectForm(TelcellInvoiceUrl.For(ReadTestMode()), fields);
    }

    /// <summary>
    /// Answers one request the host forwards from the callback address declared under <c>api.callbacks</c> in
    /// <c>plugin.json</c>: Telcell's payment result. The host authenticates nothing for a callback, so the answer rests
    /// on the form fields and the checksum alone (see <see cref="TelcellCallbackProcessor"/>). The reply is the plain
    /// text Telcell waits for, <c>OK</c> or a refusal, with HTTP 200.
    /// </summary>
    /// <param name="call">The callback call: the posted form is its body, and its store is the plugin-wide data store.</param>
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
        var result = await HandleCallbackAsync(form, call.Store, ct);
        return PluginReply.Raw(200, Encoding.UTF8.GetBytes(result.ResponseBody), "text/plain; charset=utf-8");
    }

    /// <summary>Verifies and decides Telcell's callback over already decoded form fields.</summary>
    /// <param name="form">The decoded form fields Telcell posted, by name.</param>
    /// <param name="store">The host's data store of the call, where reported payments are recorded.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict and the plain-text body to answer with.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    internal async Task<TelcellCallbackResult> HandleCallbackAsync(
        IReadOnlyDictionary<string, string> form, IPluginStore store, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(store);

        var shopId = GetConfig(TelcellConfigKeys.ShopId);
        var shopKey = GetConfig(TelcellConfigKeys.ShopKey);
        if (string.IsNullOrWhiteSpace(shopId) || string.IsNullOrWhiteSpace(shopKey))
        {
            _logger.LogError("Telcell callback refused: {Id} and {Key} settings are not both configured.", TelcellConfigKeys.ShopId, TelcellConfigKeys.ShopKey);
            return TelcellCallbackResult.Reject("plugin is not configured");
        }

        var processor = new TelcellCallbackProcessor(_orders, new TelcellPaidLedger(store), shopId, shopKey);
        var result = await processor.ProcessAsync(form, ct);
        if (result.Verdict == TelcellCallbackVerdict.Rejected)
        {
            // The reason is a fixed phrase; the form values are never logged because they include the checksum and the payer.
            _logger.LogWarning("Telcell callback refused: {Reason}.", result.Reason);
        }

        return result;
    }

    /// <inheritdoc/>
    public Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        // The plugin makes no status query, so the answer is only what a verified callback recorded. An order we do not
        // know is Pending, never Declined: after a restart the memory is empty and a paid order must not be reported
        // as failed.
        var order = _orders.Find(gatewayOrderId);
        var status = order is { State: TelcellOrderState.Paid }
            ? new GatewayPaymentStatus(
                GatewayPaymentState.Paid, null, TelcellRawStatus.Paid, order.AmountMinor, ArmenianDram)
            : new GatewayPaymentStatus(
                GatewayPaymentState.Pending, null, order is null ? TelcellRawStatus.Unknown : TelcellRawStatus.Registered);
        return Task.FromResult(status);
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

        return RefundAsync(instruction.GatewayOrderId, instruction.AmountMinor, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: refunds are not supported.</exception>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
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

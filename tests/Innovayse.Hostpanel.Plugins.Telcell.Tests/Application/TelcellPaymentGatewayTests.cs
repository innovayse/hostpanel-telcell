using Innovayse.Hostpanel.Plugins.Telcell.Application;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Application;

/// <summary>Tests for <see cref="TelcellPaymentGateway"/>: the invoice form, status mapping and callback handling.</summary>
public class TelcellPaymentGatewayTests
{
    /// <summary>Builds a payment instruction for a 1500.00 AMD invoice.</summary>
    /// <param name="language">The ISO 639-1 language, or <see langword="null"/>.</param>
    /// <param name="description">The description.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(string? language = null, string? description = TelcellTestData.Description)
    {
        return new PaymentInstruction(
            TelcellTestData.OrderNumber, TelcellTestData.AmountMinor, "https://panel.example.com/pay/result", description, language);
    }

    /// <summary>Reads a field of the invoice form.</summary>
    /// <param name="form">The form.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value.</returns>
    private static string Field(TelcellRedirectForm form, string name)
    {
        return form.Fields.Single(field => field.Key == name).Value;
    }

    /// <summary>Decodes the description the form sends.</summary>
    /// <param name="form">The form.</param>
    /// <returns>The decoded <c>product</c> text.</returns>
    private static string Product(TelcellRedirectForm form)
    {
        Assert.True(TelcellBase64.TryDecode(Field(form, TelcellFormFields.Product), out var text));
        return text;
    }

    /// <summary>The plugin settles in Armenian dram: the currency code is the ISO 4217 numeric 051.</summary>
    [Fact]
    public void CurrencyCode_IsArmenianDram()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        Assert.Equal("051", gateway.CurrencyCode);
    }

    /// <summary>
    /// The form carries every invoice field in order, with base64 product and order number and the security code of
    /// the golden vector, and is posted to the production address by default.
    /// </summary>
    [Fact]
    public void BuildRedirectForm_CarriesTheInvoiceFields()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        var form = gateway.BuildRedirectForm(Instruction());

        Assert.Equal("https://telcellmoney.am/invoices", form.ActionUrl);
        Assert.Equal(
            new[] { "issuer", "action", "currency", "price", "product", "issuer_id", "valid_days", "lang", "security_code" },
            form.Fields.Select(field => field.Key));
        Assert.Equal(TelcellTestData.ShopId, Field(form, "issuer"));
        Assert.Equal("PostInvoice", Field(form, "action"));
        Assert.Equal("֏", Field(form, "currency"));
        Assert.Equal("1500.00", Field(form, "price"));
        Assert.Equal(TelcellTestData.DescriptionBase64, Field(form, "product"));
        Assert.Equal(TelcellTestData.OrderNumberBase64, Field(form, "issuer_id"));
        Assert.Equal("1", Field(form, "valid_days"));
        Assert.Equal("am", Field(form, "lang"));
        Assert.Equal("3857f5adaba66f9fa42b7daa2bef25ef", Field(form, "security_code"));
    }

    /// <summary>Test mode sends the payer to the test form.</summary>
    /// <param name="value">The configured toggle.</param>
    /// <param name="expected">The address expected.</param>
    [Theory]
    [InlineData("true", "https://telcellmoney.am/proto_test2/invoices")]
    [InlineData("True", "https://telcellmoney.am/proto_test2/invoices")]
    [InlineData("false", "https://telcellmoney.am/invoices")]
    [InlineData("yes", "https://telcellmoney.am/invoices")]
    [InlineData(null, "https://telcellmoney.am/invoices")]
    public void BuildRedirectForm_FollowsTestMode(string? value, string expected)
    {
        var gateway = TelcellTestData.Gateway(
            TelcellTestData.Book(), new Dictionary<string, string?> { [TelcellConfigKeys.TestMode] = value });

        Assert.Equal(expected, gateway.BuildRedirectForm(Instruction()).ActionUrl);
    }

    /// <summary>A configured validity is sent and signed.</summary>
    [Fact]
    public void BuildRedirectForm_SendsTheConfiguredValidity()
    {
        var gateway = TelcellTestData.Gateway(
            TelcellTestData.Book(), new Dictionary<string, string?> { [TelcellConfigKeys.ValidDays] = "7" });

        var form = gateway.BuildRedirectForm(Instruction());

        Assert.Equal("7", Field(form, "valid_days"));
        Assert.NotEqual("3857f5adaba66f9fa42b7daa2bef25ef", Field(form, "security_code"));
    }

    /// <summary>A validity that is not a whole number in range is a configuration error naming the setting.</summary>
    /// <param name="value">The configured validity.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("31")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("abc")]
    public void BuildRedirectForm_RefusesAnInvalidValidity(string value)
    {
        var gateway = TelcellTestData.Gateway(
            TelcellTestData.Book(), new Dictionary<string, string?> { [TelcellConfigKeys.ValidDays] = value });

        var error = Assert.Throws<InvalidOperationException>(() => gateway.BuildRedirectForm(Instruction()));

        Assert.Contains("VALID_DAYS", error.Message);
    }

    /// <summary>The shop key never appears in the redirect.</summary>
    [Fact]
    public void BuildRedirectForm_NeverContainsTheShopKey()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        Assert.DoesNotContain(TelcellTestData.ShopKey, gateway.BuildRedirectForm(Instruction()).ToQueryUrl());
    }

    /// <summary>The payer's language wins, then the configured one, then Armenian.</summary>
    /// <param name="instructionLanguage">The language in the instruction.</param>
    /// <param name="configured">The configured language code.</param>
    /// <param name="expected">The wire code expected.</param>
    [Theory]
    [InlineData("ru", "en", "ru")]
    [InlineData("hy", "en", "am")]
    [InlineData("en", null, "en")]
    [InlineData(null, "EN", "en")]
    [InlineData("de", "ru", "ru")]
    [InlineData(null, null, "am")]
    [InlineData(null, "xx", "am")]
    public void BuildRedirectForm_ChoosesTheLanguage(string? instructionLanguage, string? configured, string expected)
    {
        var gateway = TelcellTestData.Gateway(
            TelcellTestData.Book(), new Dictionary<string, string?> { [TelcellConfigKeys.Language] = configured });

        Assert.Equal(expected, Field(gateway.BuildRedirectForm(Instruction(instructionLanguage)), "lang"));
    }

    /// <summary>A blank description falls back to the order number, control characters are stripped and the length is bounded.</summary>
    [Fact]
    public void BuildRedirectForm_CleansTheDescription()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        Assert.Equal(TelcellTestData.OrderNumber, Product(gateway.BuildRedirectForm(Instruction(description: "  "))));
        Assert.Equal("a b", Product(gateway.BuildRedirectForm(Instruction(description: "a\nb"))));
        Assert.Equal(255, Product(gateway.BuildRedirectForm(Instruction(description: new string('x', 500)))).Length);
    }

    /// <summary>A description cut at the limit never splits a surrogate pair.</summary>
    [Fact]
    public void BuildRedirectForm_DoesNotSplitASurrogatePairWhenCutting()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());
        var description = new string('x', 254) + "\U0001F600" + "tail";

        Assert.Equal(new string('x', 254), Product(gateway.BuildRedirectForm(Instruction(description: description))));
    }

    /// <summary>A missing shop id or shop key is a configuration error that names the setting.</summary>
    /// <param name="key">The setting removed.</param>
    [Theory]
    [InlineData(TelcellConfigKeys.ShopId)]
    [InlineData(TelcellConfigKeys.ShopKey)]
    public void BuildRedirectForm_ThrowsWhenARequiredSettingIsMissing(string key)
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book(), new Dictionary<string, string?> { [key] = null });

        var error = Assert.Throws<InvalidOperationException>(() => gateway.BuildRedirectForm(Instruction()));

        Assert.Contains(key, error.Message);
    }

    /// <summary>An empty or oversized order number and a non-positive amount are refused before anything is sent.</summary>
    [Fact]
    public void BuildRedirectForm_RefusesInvalidInstructions()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        Assert.Throws<ArgumentException>(() => gateway.BuildRedirectForm(Instruction() with { OrderNumber = " " }));
        Assert.Throws<ArgumentException>(() => gateway.BuildRedirectForm(Instruction() with { OrderNumber = new string('9', 65) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => gateway.BuildRedirectForm(Instruction() with { AmountMinor = 0 }));
    }

    /// <summary>Creating a payment returns the order number as gateway id and a redirect to Telcell, and registers the order.</summary>
    /// <returns>A task that completes when the session has been checked.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ReturnsTheSessionAndRegistersTheOrder()
    {
        var book = TelcellTestData.Book();
        var gateway = TelcellTestData.Gateway(book);

        var session = await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal(TelcellTestData.OrderNumber, session.GatewayOrderId);
        Assert.StartsWith("https://telcellmoney.am/invoices?issuer=10001&action=PostInvoice&currency=%D6%8F&price=1500.00", session.RedirectUrl);
        Assert.Equal(TelcellOrderState.Registered, TelcellTestData.StateOf(book, TelcellTestData.OrderNumber));
    }

    /// <summary>An order that is not known, or known but unpaid, reads Pending, never Declined.</summary>
    /// <returns>A task that completes when both statuses have been checked.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPendingUntilPaid()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        var unknown = await gateway.GetStatusAsync(TelcellTestData.OrderNumber, CancellationToken.None);
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        var registered = await gateway.GetStatusAsync(TelcellTestData.OrderNumber, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, unknown.State);
        Assert.Equal(TelcellRawStatus.Unknown, unknown.RawStatus);
        Assert.Equal(GatewayPaymentState.Pending, registered.State);
        Assert.Equal(TelcellRawStatus.Registered, registered.RawStatus);
    }

    /// <summary>After a verified callback the status is Paid with the amount and currency.</summary>
    /// <returns>A task that completes when the status has been checked.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPaidAfterAVerifiedCallback()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        await gateway.HandleCallbackAsync(TelcellTestData.CallbackForm(), new FakePluginStore(), CancellationToken.None);

        var status = await gateway.GetStatusAsync(TelcellTestData.OrderNumber, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(TelcellRawStatus.Paid, status.RawStatus);
        Assert.Equal(TelcellTestData.AmountMinor, status.AmountMinor);
        Assert.Equal("051", status.Currency);
    }

    /// <summary>A forged callback through the gateway leaves the payment pending.</summary>
    /// <returns>A task that completes when the status has been checked.</returns>
    [Fact]
    public async Task HandleCallback_KeepsThePaymentPendingOnAForgedChecksum()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var result = await gateway.HandleCallbackAsync(
            TelcellTestData.CallbackForm(shopKey: "wrong"), new FakePluginStore(), CancellationToken.None);
        var status = await gateway.GetStatusAsync(TelcellTestData.OrderNumber, CancellationToken.None);

        Assert.Equal(TelcellCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>Without the shop key the plugin refuses every callback instead of skipping verification.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task HandleCallback_RefusesEverythingWhenTheShopKeyIsMissing()
    {
        var book = TelcellTestData.Book();
        var gateway = TelcellTestData.Gateway(book, new Dictionary<string, string?> { [TelcellConfigKeys.ShopKey] = null });
        book.Register(TelcellTestData.OrderNumber, TelcellTestData.AmountMinor);

        var result = await gateway.HandleCallbackAsync(TelcellTestData.CallbackForm(), new FakePluginStore(), CancellationToken.None);

        Assert.Equal(TelcellCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(TelcellOrderState.Registered, TelcellTestData.StateOf(book, TelcellTestData.OrderNumber));
    }

    /// <summary>Refunds are not supported, so a refund says so instead of pretending to succeed.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task RefundAsync_IsNotSupported()
    {
        IPaymentPlugin gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        await Assert.ThrowsAsync<NotSupportedException>(
            () => gateway.RefundAsync(TelcellTestData.OrderNumber, 100, CancellationToken.None));
        await Assert.ThrowsAsync<NotSupportedException>(
            () => gateway.RefundAsync(new RefundInstruction(TelcellTestData.OrderNumber, 100, "refund-1", AlreadyRefundedMinor: 0), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>(() => gateway.RefundAsync(null!, CancellationToken.None));
    }

    /// <summary>The callback call answers a raw 200 text/plain OK and records the payment in the call's store.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_AnswersARawOkAndRecordsThePaymentInTheStore()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        var store = new FakePluginStore();

        var reply = await gateway.HandleAsync(TelcellTestData.CallbackCall(TelcellTestData.CallbackForm(), store), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType);
        Assert.Equal("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
        Assert.Single(store.Values);
    }

    /// <summary>The dram sign survives the form encoding of the body, so the checksum still matches after parsing.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_VerifiesTheDramSignThroughTheFormBody()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        var reply = await gateway.HandleAsync(
            TelcellTestData.CallbackCall(TelcellTestData.CallbackForm(info: "a b+c"), new FakePluginStore()), CancellationToken.None);

        Assert.Equal("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
    }

    /// <summary>A forged callback is answered with the refusal text, not OK, and nothing is stored.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAForgedCallbackWithoutStoringIt()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());
        var store = new FakePluginStore();

        var reply = await gateway.HandleAsync(
            TelcellTestData.CallbackCall(TelcellTestData.CallbackForm(shopKey: "wrong"), store), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.NotEqual("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
        Assert.Empty(store.Values);
    }

    /// <summary>An empty body is refused rather than throwing.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAnEmptyBody()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        var reply = await gateway.HandleAsync(
            TelcellTestData.CallbackCall(new Dictionary<string, string>(), new FakePluginStore()), CancellationToken.None);

        Assert.NotEqual("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
    }

    /// <summary>A call from a panel rather than from outside is a 403 problem, never a payment decision.</summary>
    /// <param name="area">The panel the call claims to come from.</param>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Theory]
    [InlineData(PluginArea.Client)]
    [InlineData(PluginArea.Admin)]
    public async Task HandleAsync_RefusesACallThatIsNotACallback(PluginArea area)
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());
        var store = new FakePluginStore();

        var reply = await gateway.HandleAsync(
            TelcellTestData.CallbackCall(TelcellTestData.CallbackForm(), store, area), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal(403, reply.Status);
        Assert.Empty(store.Values);
    }

    /// <summary>A null call is refused.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesANullCall()
    {
        var gateway = TelcellTestData.Gateway(TelcellTestData.Book());

        await Assert.ThrowsAsync<ArgumentNullException>(() => gateway.HandleAsync(null!, CancellationToken.None));
    }

    /// <summary>The gateway is an endpoints plugin: the host reaches the callback through <see cref="IPluginEndpoints"/>.</summary>
    [Fact]
    public void Gateway_ImplementsThePluginEndpointsContract()
    {
        Assert.IsAssignableFrom<IPluginEndpoints>(TelcellTestData.Gateway(TelcellTestData.Book()));
    }
}

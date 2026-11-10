using Innovayse.Hostpanel.Plugins.Telcell.Application;
using Innovayse.Hostpanel.Plugins.Telcell.Domain;
using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Storage;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;

/// <summary>Builders shared by the test classes: configuration, gateways and signed callback forms.</summary>
internal static class TelcellTestData
{
    /// <summary>A made-up shop id; not a real Telcell merchant.</summary>
    public const string ShopId = "10001";

    /// <summary>A made-up shop key; not a real credential.</summary>
    public const string ShopKey = "test-shop-key";

    /// <summary>A made-up payer wallet.</summary>
    public const string Buyer = "37400000001";

    /// <summary>The order number used by most tests.</summary>
    public const string OrderNumber = "INV7-1762257600";

    /// <summary>The base64 of <see cref="OrderNumber"/>, computed outside the plugin.</summary>
    public const string OrderNumberBase64 = "SU5WNy0xNzYyMjU3NjAw";

    /// <summary>The description used by most tests.</summary>
    public const string Description = "Invoice #7";

    /// <summary>The base64 of <see cref="Description"/>, computed outside the plugin.</summary>
    public const string DescriptionBase64 = "SW52b2ljZSAjNw==";

    /// <summary>The amount, in luma, the standard order asks for: 1500.00 AMD.</summary>
    public const long AmountMinor = 150000;

    /// <summary>The amount text matching <see cref="AmountMinor"/>.</summary>
    public const string Sum = "1500.00";

    /// <summary>Builds a configuration holding valid plugin settings.</summary>
    /// <param name="overrides">Settings that replace or add to the defaults; a <see langword="null"/> value removes the key.</param>
    /// <returns>The configuration.</returns>
    public static IConfiguration Config(Dictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            [$"integration:telcell:{TelcellConfigKeys.ShopId}"] = ShopId,
            [$"integration:telcell:{TelcellConfigKeys.ShopKey}"] = ShopKey,
        };
        foreach (var pair in overrides ?? new Dictionary<string, string?>())
        {
            values[$"integration:telcell:{pair.Key}"] = pair.Value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    /// <summary>Builds a gateway over a private order book, so tests never share state.</summary>
    /// <param name="book">The book the gateway uses.</param>
    /// <param name="overrides">Settings that replace or add to the defaults.</param>
    /// <returns>The gateway.</returns>
    public static TelcellPaymentGateway Gateway(TelcellOrderBook book, Dictionary<string, string?>? overrides = null)
    {
        return new TelcellPaymentGateway(Config(overrides), NullLogger<TelcellPaymentGateway>.Instance, book);
    }

    /// <summary>Builds a fresh, empty order book on the system clock.</summary>
    /// <returns>The book.</returns>
    public static TelcellOrderBook Book()
    {
        return new TelcellOrderBook(TimeProvider.System);
    }

    /// <summary>Builds a callback form signed with <see cref="ShopKey"/> the way Telcell signs it.</summary>
    /// <param name="orderNumber">The order number, base64 encoded into <c>issuer_id</c>.</param>
    /// <param name="sum">The amount text.</param>
    /// <param name="shopKey">The key the checksum is computed with; differs from <see cref="ShopKey"/> to forge one.</param>
    /// <param name="info">The optional <c>info</c> field, or <see langword="null"/> to leave it out.</param>
    /// <returns>The fields.</returns>
    public static Dictionary<string, string> CallbackForm(
        string orderNumber = OrderNumber, string sum = Sum, string shopKey = ShopKey, string? info = null)
    {
        var issuerId = TelcellBase64.Encode(orderNumber);
        var digest = TelcellChecksum.Compute(
            shopKey, ShopId, Buyer, TelcellFormFields.DramSign, sum, DescriptionBase64, "1", issuerId, info);
        var form = new Dictionary<string, string>
        {
            [TelcellFormFields.Buyer] = Buyer,
            [TelcellFormFields.Currency] = TelcellFormFields.DramSign,
            [TelcellFormFields.Sum] = sum,
            [TelcellFormFields.Description] = DescriptionBase64,
            [TelcellFormFields.ValidDays] = "1",
            [TelcellFormFields.IssuerId] = issuerId,
            [TelcellFormFields.Checksum] = TelcellChecksum.ToWire(digest),
        };
        if (info is not null)
        {
            form[TelcellFormFields.Info] = info;
        }

        return form;
    }

    /// <summary>Gets the state of an order the test expects to exist.</summary>
    /// <param name="book">The book.</param>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The state.</returns>
    public static TelcellOrderState StateOf(TelcellOrderBook book, string orderNumber)
    {
        return book.Find(orderNumber)!.State;
    }

    /// <summary>Encodes fields the way Telcell posts them, as an <c>application/x-www-form-urlencoded</c> body.</summary>
    /// <param name="form">The fields.</param>
    /// <returns>The body bytes.</returns>
    public static byte[] Encode(IReadOnlyDictionary<string, string> form)
    {
        var text = string.Join("&", form.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        return System.Text.Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Builds the call the host forwards for a callback: the form as the body and the given store.</summary>
    /// <param name="form">The fields Telcell posted.</param>
    /// <param name="store">The store bound to the call.</param>
    /// <param name="area">The area of the call; a callback unless a test says otherwise.</param>
    /// <returns>The call.</returns>
    public static PluginCall CallbackCall(
        IReadOnlyDictionary<string, string> form, IPluginStore store, PluginArea area = PluginArea.Callback)
    {
        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = "/result",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = new UnusedHostApi(),
            Store = store,
            Body = Encode(form),
            ContentType = "application/x-www-form-urlencoded",
        };
    }
}

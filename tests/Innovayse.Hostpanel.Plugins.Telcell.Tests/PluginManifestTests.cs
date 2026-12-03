using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Telcell.Application;
using Innovayse.Hostpanel.Plugins.Telcell.Infrastructure.Configuration;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests;

/// <summary>Tests that the shipped <c>plugin.json</c> agrees with the code the host will load.</summary>
public class PluginManifestTests
{
    /// <summary>Reads the manifest copied beside the test assembly.</summary>
    /// <returns>The parsed document; the caller disposes it.</returns>
    private static JsonDocument Load()
    {
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
    }

    /// <summary>The manifest is version 2 and declares the identity the host and docs expect.</summary>
    [Fact]
    public void Manifest_DeclaresVersionTwoAndAPaymentPlugin()
    {
        using var document = Load();
        var root = document.RootElement;

        Assert.Equal(2, root.GetProperty("manifestVersion").GetInt32());
        Assert.Equal(TelcellPaymentGateway.PluginId, root.GetProperty("id").GetString());
        Assert.Equal("Payment", root.GetProperty("type").GetString());
        Assert.Equal("1.0", root.GetProperty("sdkVersion").GetString());
        Assert.Equal("3.19.0", root.GetProperty("sdkPackageVersion").GetString());
        Assert.False(root.TryGetProperty("fields", out _), "A version 2 manifest uses typed settings, not legacy fields.");
    }

    /// <summary>The description tells the admin that only Armenian dram invoices can be paid with Telcell.</summary>
    [Fact]
    public void Manifest_DescriptionStatesTheDramOnlyCurrency()
    {
        using var document = Load();

        Assert.Contains("(AMD)", document.RootElement.GetProperty("description").GetString(), StringComparison.Ordinal);
    }

    /// <summary>The entry point names a public class in this assembly that implements the payment contract.</summary>
    [Fact]
    public void Manifest_EntryPointResolvesToAPaymentPlugin()
    {
        using var document = Load();
        var name = document.RootElement.GetProperty("entryPoint").GetString()!;

        var type = typeof(TelcellPaymentGateway).Assembly.GetType(name);

        Assert.NotNull(type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>The settings are exactly the keys the code reads, and the secret key is typed as a secret.</summary>
    [Fact]
    public void Manifest_SettingsMatchTheKeysTheCodeReads()
    {
        using var document = Load();
        var settings = document.RootElement.GetProperty("settings").EnumerateArray().ToList();

        var keys = settings.Select(setting => setting.GetProperty("key").GetString()).ToList();
        Assert.Equal(
            new[] { TelcellConfigKeys.ShopId, TelcellConfigKeys.ShopKey, TelcellConfigKeys.ValidDays, TelcellConfigKeys.Language, TelcellConfigKeys.TestMode },
            keys);

        var secret = settings.Single(setting => setting.GetProperty("key").GetString() == TelcellConfigKeys.ShopKey);
        Assert.Equal("secret", secret.GetProperty("type").GetString());
        Assert.True(secret.GetProperty("required").GetBoolean());
        Assert.False(secret.TryGetProperty("default", out _), "A secret never has a default.");
    }

    /// <summary>
    /// The plugin answers a form post session and uses SDK members that a host ships from release 0.12.0, so the manifest asks
    /// for at least that host: an older host would send the payer to the form address with a plain GET and no fields, and
    /// would not load the plugin type at all.
    /// </summary>
    [Fact]
    public void Manifest_RequiresAHostThatShipsTheSdk()
    {
        using var document = Load();

        var minimum = Version.Parse(document.RootElement.GetProperty("minHostVersion").GetString()!);

        Assert.True(minimum >= new Version(0, 12, 0), "The plugin needs the first host that ships SDK 3.19.0.");
    }

    /// <summary>
    /// The manifest declares no external origins. They are the origins a plugin's own pages may load or link to; the invoice
    /// form is rendered by the host from a form post session and needs only an absolute https action, so an origin entry
    /// would grant a page nothing and only widen what the manifest asks for.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresNoExternalOrigins()
    {
        using var document = Load();

        Assert.False(document.RootElement.TryGetProperty("externalOrigins", out _));
    }

    /// <summary>The language options are the wire codes the form uses.</summary>
    [Fact]
    public void Manifest_LanguageOptionsAreTheWireCodes()
    {
        using var document = Load();
        var language = document.RootElement.GetProperty("settings").EnumerateArray()
            .Single(setting => setting.GetProperty("key").GetString() == TelcellConfigKeys.Language);

        var values = language.GetProperty("options").EnumerateArray().Select(option => option.GetProperty("value").GetString());

        Assert.Equal(new[] { "am", "en", "ru" }, values);
        Assert.Equal("am", language.GetProperty("default").GetString());
    }

    /// <summary>The validity is a number whose default and bounds are the ones the code applies; test mode is a switch, off by default.</summary>
    [Fact]
    public void Manifest_ValidDaysAndTestModeMatchTheCode()
    {
        using var document = Load();
        var settings = document.RootElement.GetProperty("settings").EnumerateArray().ToList();
        var validDays = settings.Single(setting => setting.GetProperty("key").GetString() == TelcellConfigKeys.ValidDays);
        var testMode = settings.Single(setting => setting.GetProperty("key").GetString() == TelcellConfigKeys.TestMode);

        Assert.Equal("number", validDays.GetProperty("type").GetString());
        Assert.Equal(TelcellPaymentGateway.DefaultValidDays.ToString(System.Globalization.CultureInfo.InvariantCulture), validDays.GetProperty("default").GetString());
        Assert.Equal(TelcellPaymentGateway.MinValidDays, validDays.GetProperty("min").GetInt32());
        Assert.Equal(TelcellPaymentGateway.MaxValidDays, validDays.GetProperty("max").GetInt32());
        Assert.Equal("boolean", testMode.GetProperty("type").GetString());
        Assert.Equal("false", testMode.GetProperty("default").GetString());
    }

    /// <summary>The manifest carries release notes within the SDK limit and the version the project builds.</summary>
    [Fact]
    public void Manifest_CarriesAChangelogAndTheProjectVersion()
    {
        using var document = Load();
        var root = document.RootElement;

        var changelog = root.GetProperty("changelog").GetString();
        Assert.False(string.IsNullOrWhiteSpace(changelog));
        Assert.True(changelog!.Length <= PluginManifest.MaxChangelogLength);
        var version = typeof(TelcellPaymentGateway).Assembly.GetName().Version!;
        Assert.Equal($"{version.Major}.{version.Minor}.{version.Build}", root.GetProperty("version").GetString());
    }

    /// <summary>The SDK reads the shipped manifest: id, type, entry point and settings come through its own model.</summary>
    [Fact]
    public void Manifest_DeserializesIntoTheSdkModel()
    {
        var manifest = JsonSerializer.Deserialize<PluginManifest>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } });

        Assert.NotNull(manifest);
        Assert.Equal(TelcellPaymentGateway.PluginId, manifest!.Id);
        Assert.Equal(5, manifest.GetSettings().Count);
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships
    /// and is a real PNG within the marketplace limits: the PNG signature, at most 256 KiB, a side of 1 to 8000 pixels.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPngInsideThePackage()
    {
        using var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.png", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());

        var path = Path.Combine(AppContext.BaseDirectory, icon!);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        var bytes = File.ReadAllBytes(path);
        Assert.InRange(bytes.Length, 1, 256 * 1024);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);

        // The IHDR chunk follows the signature: width and height are big endian 32 bit numbers at offsets 16 and 20.
        var width = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
        var height = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
        Assert.InRange(width, 1, 8000);
        Assert.InRange(height, 1, 8000);
    }

    /// <summary>The manifest declares the endpoints capability and the one callback address Telcell posts to.</summary>
    [Fact]
    public void Manifest_DeclaresTheEndpointsCapabilityAndTheResultCallback()
    {
        using var document = Load();
        var root = document.RootElement;

        var capabilities = root.GetProperty("capabilities").EnumerateArray().Select(item => item.GetString());
        Assert.Contains(PluginCapabilities.Endpoints, capabilities);

        var api = root.GetProperty("api");
        Assert.False(api.TryGetProperty("client", out _), "The plugin answers no client panel route.");
        Assert.False(api.TryGetProperty("admin", out _), "The plugin answers no admin panel route.");
        var callbacks = api.GetProperty("callbacks").EnumerateArray()
            .Select(route => (route.GetProperty("method").GetString()!, route.GetProperty("path").GetString()!))
            .ToList();
        Assert.Equal(new[] { ("post", "/result") }, callbacks);
    }

    /// <summary>The callback routes pass the SDK's own check: no permission and no streaming.</summary>
    [Fact]
    public void Manifest_CallbackRoutesBreakNoSdkRule()
    {
        using var document = Load();
        var api = document.RootElement.GetProperty("api");

        var routes = api.GetProperty("callbacks").EnumerateArray()
            .Select(route => new PluginRoute
            {
                Method = Enum.Parse<PluginRouteMethod>(route.GetProperty("method").GetString()!, ignoreCase: true),
                Path = route.GetProperty("path").GetString()!,
                Permission = route.TryGetProperty("permission", out var permission) ? permission.GetString() : null,
                Streaming = route.TryGetProperty("streaming", out var streaming) && streaming.GetBoolean(),
            })
            .ToList();

        Assert.Empty(new PluginApi { Callbacks = routes }.CallbackProblems());
    }

    /// <summary>The entry point implements the endpoints contract the host reaches the callbacks through.</summary>
    [Fact]
    public void Manifest_EntryPointImplementsThePluginEndpointsContract()
    {
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(TelcellPaymentGateway)));
    }

    /// <summary>The plugin is built against the pinned SDK major, which is what the host checks.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkMajor3()
    {
        var sdk = typeof(IPaymentPlugin).Assembly.GetName();

        Assert.Equal("Hostpanel.Sdk", sdk.Name);
        Assert.Equal(3, sdk.Version!.Major);
        var referenced = typeof(TelcellPaymentGateway).Assembly.GetReferencedAssemblies().Single(assembly => assembly.Name == sdk.Name);
        Assert.Equal(3, referenced.Version!.Major);
    }
}

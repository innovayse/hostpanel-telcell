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
        Assert.False(root.TryGetProperty("fields", out _), "A version 2 manifest uses typed settings, not legacy fields.");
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

    /// <summary>Every text key a setting refers to exists in English, Russian and Armenian.</summary>
    [Fact]
    public void Manifest_EveryTextKeyExistsInEveryLocale()
    {
        using var document = Load();
        var root = document.RootElement;
        var referenced = new List<string>();
        foreach (var setting in root.GetProperty("settings").EnumerateArray())
        {
            referenced.Add(setting.GetProperty("label").GetString()!);
            if (setting.TryGetProperty("description", out var description))
            {
                referenced.Add(description.GetString()!);
            }

            if (setting.TryGetProperty("options", out var options))
            {
                referenced.AddRange(options.EnumerateArray().Select(option => option.GetProperty("label").GetString()!));
            }
        }

        foreach (var locale in new[] { "en", "ru", "hy" })
        {
            var texts = root.GetProperty("locales").GetProperty(locale);
            foreach (var key in referenced)
            {
                Assert.True(texts.TryGetProperty(key, out var text) && !string.IsNullOrWhiteSpace(text.GetString()), $"{locale} is missing '{key}'.");
            }
        }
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
    /// and is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());

        var path = Path.Combine(AppContext.BaseDirectory, icon!);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = System.Xml.Linq.XDocument.Load(path).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[] { "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set" };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase), $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.StartsWith("#", attribute.Value);
                }

                if (attribute.Name.LocalName != "xmlns" && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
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

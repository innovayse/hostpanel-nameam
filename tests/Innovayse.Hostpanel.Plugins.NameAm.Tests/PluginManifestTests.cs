using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Application;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests;

/// <summary>
/// Tests for <c>plugin.json</c>, read the way the host reads it: the SDK's <see cref="PluginManifest"/> with
/// case-insensitive names and camel case enum names. They pin what an installation relies on: the plugin id, the type,
/// the capabilities that must agree with the interfaces the class implements, and the setting keys that stored values
/// refer to.
/// </summary>
public sealed partial class PluginManifestTests
{
    /// <summary>The JSON options the host deserialises manifests with.</summary>
    private static readonly JsonSerializerOptions HostJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The locales every manifest text must exist in.</summary>
    private static readonly string[] RequiredLocales = ["en", "ru", "hy"];

    /// <summary>The setting keys the host already stores for Name.am, which installed values keep.</summary>
    private static readonly string[] StoredSettingKeys = ["email", "password", "api_url"];

    /// <summary>Matches a text key: dot separated words with no spaces, such as <c>setting.apiUrl</c>.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"\A[a-zA-Z][a-zA-Z0-9]*(\.[a-zA-Z][a-zA-Z0-9]*)+\z")]
    private static partial Regex TextKeyPattern();

    /// <summary>Reads the version of the SDK package that <c>Directory.Packages.props</c> pins.</summary>
    /// <returns>The version without the brackets of an exact pin.</returns>
    private static string PinnedSdkVersion()
    {
        var pin = PluginFiles.LoadXml("Directory.Packages.props")
            .Descendants("PackageVersion")
            .Single(element => (string?)element.Attribute("Include") == "Hostpanel.Sdk");
        return ((string?)pin.Attribute("Version")).Present().Trim('[', ']');
    }

    /// <summary>Reads the manifest that ships with the plugin.</summary>
    /// <returns>The parsed manifest.</returns>
    private static PluginManifest ReadManifest()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), HostJsonOptions).Present();
    }

    /// <summary>
    /// The id, the type, the owner and the manifest version are the ones the installation is built on.
    /// </summary>
    [Fact]
    public void Manifest_IsAVersion2RegistrarPluginOwnedByInnovayse()
    {
        var manifest = ReadManifest();

        manifest.ManifestVersion.Should().Be(2);
        manifest.Id.Should().Be("nameam", "stored settings refer to this id");
        manifest.Id.Should().Be(NameAmRegistrarPlugin.PluginId);
        manifest.Type.Should().Be(PluginType.Registrar);
        manifest.Author.Should().Be("Innovayse");
        manifest.SdkVersion.Should().Be("1.0", "the host accepts exactly this manifest level today");
    }

    /// <summary>The manifest version is the assembly version, so a release cannot ship one without the other.</summary>
    [Fact]
    public void Manifest_VersionEqualsTheAssemblyVersion()
    {
        var manifest = ReadManifest();
        var assemblyVersion = typeof(NameAmRegistrarPlugin).Assembly.GetName().Version.Present();

        manifest.Version.Should().Be($"{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}");
    }

    /// <summary>
    /// The entry point names a public type of the plugin assembly that implements the registrar contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsARegistrarOperationsPluginInThePluginAssembly()
    {
        var manifest = ReadManifest();

        var entry = typeof(NameAmRegistrarPlugin).Assembly.GetType(manifest.EntryPoint, throwOnError: false).Present();

        entry.IsPublic.Should().BeTrue();
        typeof(IRegistrarOperationsPlugin).IsAssignableFrom(entry).Should().BeTrue();
        typeof(IRegistrarPlugin).IsAssignableFrom(entry).Should().BeTrue();
    }

    /// <summary>
    /// The capability list agrees with the code: each capability names an interface the plugin implements, and each
    /// optional interface it implements is listed.
    /// </summary>
    [Fact]
    public void Manifest_CapabilitiesAgreeWithTheImplementedInterfaces()
    {
        var capabilities = ReadManifest().Capabilities;
        var plugin = typeof(NameAmRegistrarPlugin);

        capabilities.Should().BeEquivalentTo(
            PluginCapabilities.RegistrarOperations,
            PluginCapabilities.RegistrarWhois,
            PluginCapabilities.RegistrarDomainList,
            PluginCapabilities.RegistrarDnssec,
            PluginCapabilities.RegistrarBalance);
        typeof(IRegistrarOperationsPlugin).IsAssignableFrom(plugin).Should()
            .Be(capabilities.Contains(PluginCapabilities.RegistrarOperations));
        typeof(IRegistrarWhoisPlugin).IsAssignableFrom(plugin).Should()
            .Be(capabilities.Contains(PluginCapabilities.RegistrarWhois));
        typeof(IRegistrarDomainListPlugin).IsAssignableFrom(plugin).Should()
            .Be(capabilities.Contains(PluginCapabilities.RegistrarDomainList));
        typeof(IRegistrarDnssecPlugin).IsAssignableFrom(plugin).Should()
            .Be(capabilities.Contains(PluginCapabilities.RegistrarDnssec));
        typeof(IRegistrarBalancePlugin).IsAssignableFrom(plugin).Should()
            .Be(capabilities.Contains(PluginCapabilities.RegistrarBalance));
        typeof(IRegistrarEmailForwardingPlugin).IsAssignableFrom(plugin).Should()
            .Be(capabilities.Contains(PluginCapabilities.RegistrarEmailForwarding));
        typeof(IRegistrarDnsManagementPlugin).IsAssignableFrom(plugin).Should()
            .Be(capabilities.Contains(PluginCapabilities.RegistrarDnsManagement));
    }

    /// <summary>
    /// The plugin is built on SDK 3.19.0, which Hostpanel first ships in 0.12.0, so the manifest asks for that host:
    /// an older one cannot load the package, and the marketplace refuses a minimum below the host that ships the SDK.
    /// </summary>
    [Fact]
    public void Manifest_AsksForTheFirstHostThatShipsItsSdk()
    {
        ReadManifest().MinHostVersion.Should().Be("0.12.0");
    }

    /// <summary>
    /// The manifest carries the version of the SDK package the plugin was built against, the one the build stamps, and
    /// it is the version of the SDK assembly the plugin compiles against.
    /// </summary>
    [Fact]
    public void Manifest_StampsTheSdkPackageVersionItIsBuiltAgainst()
    {
        var sdk = typeof(IRegistrarPlugin).Assembly.GetName().Version.Present();

        ReadManifest().SdkPackageVersion.Should().Be($"{sdk.Major}.{sdk.Minor}.{sdk.Build}");
        ReadManifest().SdkPackageVersion.Should().Be(PinnedSdkVersion());
    }

    /// <summary>
    /// The detail of every status report is a key that the manifest defines in English, Russian and Armenian, because
    /// the host resolves it through the locales of the manifest and would show an undefined key as it stands.
    /// </summary>
    [Fact]
    public void StatusDetails_AreKeysDefinedInEveryLanguage()
    {
        var locales = ReadManifest().Locales;
        string[] details =
        [
            NameAmStatusReports.ConnectedWithApiKey,
            NameAmStatusReports.ConnectedWithPassword,
            NameAmStatusReports.NotConfigured,
            NameAmStatusReports.AccessDenied,
            NameAmStatusReports.Unreachable,
        ];

        foreach (var locale in RequiredLocales)
        {
            locales[locale].Keys.Should().Contain(details, $"{locale} must word every status detail");
        }
    }

    /// <summary>
    /// The setting keys are the ones the host already stores for Name.am, so installed values carry over, and they are
    /// declared typed.
    /// </summary>
    [Fact]
    public void Settings_AreTheStoredKeysAndTyped()
    {
        var manifest = ReadManifest();

        manifest.Fields.Should().BeEmpty();
        manifest.Settings.Select(setting => setting.Key).Should().Equal(StoredSettingKeys);
        manifest.Settings.Single(setting => setting.Key == "password").Type.Should().Be(PluginSettingType.Secret);
        manifest.Settings.Single(setting => setting.Key == "api_url").Type.Should().Be(PluginSettingType.Url);
        manifest.Settings.Single(setting => setting.Key == "email").Type.Should().Be(PluginSettingType.Text);
    }

    /// <summary>
    /// Only the credential is required: an API key needs no e-mail, so the e-mail is checked by the plugin when the
    /// credential is a password. There is no test mode setting, because the documentation of Name.am shows no mode in
    /// which nothing is bought.
    /// </summary>
    [Fact]
    public void Settings_RequireOnlyTheCredential_AndOfferNoTestMode()
    {
        var manifest = ReadManifest();

        manifest.Settings.Where(setting => setting.Required).Select(setting => setting.Key).Should().Equal("password");
        manifest.Settings.Select(setting => setting.Key).Should().NotContain("test_mode");
        manifest.Settings.Select(setting => setting.ConnectionRole).Should().NotContain(RegistrarConnectionRole.TestMode);
        PluginFiles.ReadManifestText().Should().NotContainEquivalentOf("testmode").And.NotContainEquivalentOf("test mode");
    }

    /// <summary>
    /// The credential setting is labelled as a key or a password in every language and says where a key comes from, so
    /// the administrator is not led to believe it holds only a password.
    /// </summary>
    [Fact]
    public void CredentialSetting_NamesTheKeyAndThePasswordInEveryLanguage()
    {
        var locales = ReadManifest().Locales;

        foreach (var locale in RequiredLocales)
        {
            locales[locale]["setting.password.help"].Should().Contain("nk_live_");
        }

        locales["en"]["setting.password"].Should().Contain("API key").And.Contain("password");
    }

    /// <summary>
    /// The settings declare which member of the connection each one fills, so the host builds the connection from them
    /// whatever they are called: the e-mail address is the account name and the secret, an API key or a password, is the
    /// API key.
    /// </summary>
    [Fact]
    public void Settings_DeclareTheConnectionRoleOfEverySetting()
    {
        var roles = ReadManifest().Settings.ToDictionary(setting => setting.Key, setting => setting.ConnectionRole);

        roles.Should().Equal(new Dictionary<string, RegistrarConnectionRole?>
        {
            ["email"] = RegistrarConnectionRole.AccountName,
            ["password"] = RegistrarConnectionRole.ApiKey,
            ["api_url"] = RegistrarConnectionRole.ApiUrl,
        });
    }

    /// <summary>English, Russian and Armenian define the same keys.</summary>
    [Fact]
    public void Locales_DefineTheSameKeysInEveryLanguage()
    {
        var locales = ReadManifest().Locales;

        locales.Keys.Should().BeEquivalentTo(RequiredLocales);
        foreach (var locale in RequiredLocales)
        {
            locales[locale].Keys.Should().BeEquivalentTo(locales["en"].Keys, $"{locale} must mirror en");
            locales[locale].Values.Should().OnlyContain(text => !string.IsNullOrWhiteSpace(text));
        }
    }

    /// <summary>Every label and description that is written as a key exists in the English locale.</summary>
    [Fact]
    public void Settings_TextKeysExistInTheEnglishLocale()
    {
        var manifest = ReadManifest();
        var english = manifest.Locales["en"];

        foreach (var setting in manifest.GetSettings())
        {
            foreach (var text in new[] { setting.Label, setting.Description })
            {
                if (text is not null && TextKeyPattern().IsMatch(text))
                {
                    english.Should().ContainKey(text);
                }
            }
        }
    }

    /// <summary>
    /// The manifest names an icon inside the package and a hex colour for the fallback block, and the icon file ships
    /// and is a square PNG (the PNG signature and an <c>IHDR</c> chunk) of at most 256 KiB: the Name.am favicon mark,
    /// never the wide wordmark, which the host and the marketplace would shrink to a few pixels.
    /// </summary>
    [Fact]
    public void Manifest_IconIsASquarePngInsideThePackage()
    {
        using var manifest = PluginFiles.ReadManifestDocument();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        icon.Should().Be("assets/icon.png");
        manifest.RootElement.GetProperty("color").GetString().Should().MatchRegex("^#[0-9a-fA-F]{6}$");

        var iconParts = icon.Present().Split('/');
        PluginFiles.Exists(iconParts).Should().BeTrue("the icon named by plugin.json must ship beside the manifest");

        var bytes = File.ReadAllBytes(PluginFiles.FilePath(iconParts));
        bytes.Should().StartWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "the icon must be a PNG");
        bytes.Length.Should().BeLessThanOrEqualTo(256 * 1024, "the icon may be at most 256 KiB");

        // The IHDR chunk holds the width and the height as big-endian integers at bytes 16 to 23.
        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        width.Should().Be(height, "the icon is a square mark, not a wide wordmark");
    }
}

using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// Turns the answer of the connection test into the report the admin sees on the Integrations page. A refusal of an
/// operation can only be called access denied, a report has a sentence of its own, so the credential in use, a key or a
/// password, is named. The detail of a report is a key of the manifest locales (<c>plugin.json</c>, in English,
/// Russian and Armenian), not a sentence: the host resolves it in the language of the admin, as it does a setting
/// label. A detail never carries a credential, an account or a word Name.am wrote.
/// </summary>
internal static class NameAmStatusReports
{
    /// <summary>The locale key of the sentence that says Name.am accepted the API key.</summary>
    public const string ConnectedWithApiKey = "status.connectedWithApiKey";

    /// <summary>
    /// The locale key of the sentence that says Name.am accepted the e-mail and the password of the account.
    /// </summary>
    public const string ConnectedWithPassword = "status.connectedWithPassword";

    /// <summary>
    /// The locale key of the sentence that says the credential is missing or unusable, or the saved address is not an
    /// https address.
    /// </summary>
    public const string NotConfigured = "status.notConfigured";

    /// <summary>The locale key of the sentence that says Name.am refused the credential.</summary>
    public const string AccessDenied = "status.accessDenied";

    /// <summary>The locale key of the sentence that says Name.am gave no usable answer.</summary>
    public const string Unreachable = "status.unreachable";

    /// <summary>Builds the report of a connection test.</summary>
    /// <param name="test">The answer of the connection test.</param>
    /// <param name="registrar">The account the test ran with.</param>
    /// <returns>Healthy for an account that works, otherwise unavailable; the detail is a locale key.</returns>
    public static PluginStatusReport From(PanelConnectionTestResult test, RegistrarConnection registrar)
    {
        return test.Outcome switch
        {
            PanelConnectionOutcome.Connected => new PluginStatusReport(PluginHealth.Healthy, Connected(registrar)),
            PanelConnectionOutcome.NotConfigured => new PluginStatusReport(PluginHealth.Unavailable, NotConfigured),
            PanelConnectionOutcome.AuthenticationFailed =>
                new PluginStatusReport(PluginHealth.Unavailable, AccessDenied),
            _ => new PluginStatusReport(PluginHealth.Unavailable, Unreachable),
        };
    }

    /// <summary>Names the credential that was accepted.</summary>
    /// <param name="registrar">The account the test ran with.</param>
    /// <returns>The locale key of the sentence for an API key or for a password.</returns>
    private static string Connected(RegistrarConnection registrar)
    {
        return NameAmConnection.IsApiKey(registrar.ApiKey) ? ConnectedWithApiKey : ConnectedWithPassword;
    }
}

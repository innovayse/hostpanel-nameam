namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The keys of the settings the administrator saves, as <c>plugin.json</c> declares them. They are the keys the host
/// stored for Name.am before the plugin, so a saved account keeps working. The status check reads them because it has
/// no connection to take them from.
/// </summary>
internal static class NameAmConfigKeys
{
    /// <summary>The account e-mail; the account name of the connection.</summary>
    public const string Email = "email";

    /// <summary>The API key or the account password; the API key of the connection.</summary>
    public const string Credential = "password";

    /// <summary>The address of the API; empty for the public one.</summary>
    public const string ApiUrl = "api_url";
}

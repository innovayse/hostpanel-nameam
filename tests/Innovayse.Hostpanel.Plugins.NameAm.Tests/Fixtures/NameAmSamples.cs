using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// The contexts the tests send. Every account, name and contact is invented and cannot work anywhere.
/// </summary>
public static class NameAmSamples
{
    /// <summary>The address of the API the tests use; the stand-in answers whatever it is.</summary>
    public const string ApiUrl = "https://api.name.am.test";

    /// <summary>The domain the tests work with.</summary>
    public const string DomainName = "example.am";

    /// <summary>The authorization code of the sample transfer. Invented.</summary>
    public const string EppCode = "epp-secret-5521";

    /// <summary>The e-mail address of the sample contact. Invented.</summary>
    public const string ContactEmail = "ani@example.test";

    /// <summary>Gets the domain the registrar holds.</summary>
    public static RegistrarDomain Domain { get; } = new(DomainName, DomainName);

    /// <summary>Gets a complete registrant contact.</summary>
    public static RegistrarContact Contact { get; } = new(
        "Ani",
        "Hakobyan",
        null,
        ContactEmail,
        "+374.10123456",
        "1 Main St",
        null,
        "Yerevan",
        "Yerevan",
        "0010",
        "AM");

    /// <summary>Gets contacts for the other roles that differ from the registrant. Invented.</summary>
    public static RegistrarRoleContacts RoleContacts { get; } =
        new(Contact with { FirstName = "Other" }, null, null);

    /// <summary>Gets one extended attribute of the kind a registry asks for. Invented.</summary>
    public static IReadOnlyDictionary<string, string> ExtendedAttributes { get; } =
        new Dictionary<string, string> { ["registrant-kind"] = "individual" };

    /// <summary>Builds the account the stand-in accepts: the e-mail and the password.</summary>
    /// <returns>The connection.</returns>
    public static RegistrarConnection Connection()
    {
        return new RegistrarConnection(StubNameAmServer.Email, StubNameAmServer.Password, ApiUrl, null, false);
    }

    /// <summary>Builds the account the stand-in accepts through an API key, with no e-mail.</summary>
    /// <returns>The connection.</returns>
    public static RegistrarConnection ApiKeyConnection()
    {
        return new RegistrarConnection(null, StubNameAmServer.ApiKey, ApiUrl, null, false);
    }

    /// <summary>Builds an account that is not saved, or only half saved.</summary>
    /// <param name="accountName">The e-mail, or <see langword="null"/>.</param>
    /// <param name="apiKey">The password, or <see langword="null"/>.</param>
    /// <param name="apiUrl">The address, or <see langword="null"/>.</param>
    /// <returns>The connection.</returns>
    public static RegistrarConnection Account(string? accountName, string? apiKey, string? apiUrl = ApiUrl)
    {
        return new RegistrarConnection(accountName, apiKey, apiUrl, null, false);
    }

    /// <summary>Builds the connection and the domain in one context.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    public static RegistrarDomainContext DomainContext(string name = DomainName)
    {
        return new RegistrarDomainContext(Connection(), new RegistrarDomain(name, name));
    }

    /// <summary>Builds a registration of the sample domain for one year.</summary>
    /// <returns>The context.</returns>
    public static RegistrarRegisterContext Register()
    {
        IReadOnlyList<string> nameservers = ["ns1.example.test", "ns2.example.test"];
        return new RegistrarRegisterContext(Connection(), DomainName, 1, false, false, nameservers, Contact);
    }

    /// <summary>Builds an incoming transfer of the sample domain.</summary>
    /// <returns>The context.</returns>
    public static RegistrarTransferContext Transfer()
    {
        return new RegistrarTransferContext(Connection(), DomainName, EppCode, false, Contact);
    }

    /// <summary>Builds a renewal of the sample domain.</summary>
    /// <param name="years">The years to add.</param>
    /// <param name="currentExpiresAt">The expiry the host held, or <see langword="null"/>.</param>
    /// <returns>The context.</returns>
    public static RegistrarRenewContext Renew(int years, DateTimeOffset? currentExpiresAt)
    {
        return new RegistrarRenewContext(Connection(), Domain, years, currentExpiresAt);
    }

    /// <summary>Builds a switch of the sample domain.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <returns>The context.</returns>
    public static RegistrarFlagContext Flag(bool enabled)
    {
        return new RegistrarFlagContext(Connection(), Domain, enabled);
    }

    /// <summary>Builds a DNS record of the sample zone.</summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The host.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority, or <see langword="null"/>.</param>
    /// <returns>The record, without a registrar side id.</returns>
    public static RegistrarDnsRecord Record(
        RegistrarDnsRecordType type,
        string host,
        string value,
        int ttl = 300,
        int? priority = null)
    {
        return new RegistrarDnsRecord(null, type, host, value, ttl, priority);
    }
}

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// The record types the plugin offers the host, spelled as Name.am spells
/// them. A zone can hold other types, which the plugin keeps untouched.
/// </summary>
public static class NameAmRecordTypes
{
    /// <summary>An IPv4 address.</summary>
    public const string A = "A";

    /// <summary>An IPv6 address.</summary>
    public const string Aaaa = "AAAA";

    /// <summary>An alias to another name.</summary>
    public const string Cname = "CNAME";

    /// <summary>A mail exchanger; it has a priority.</summary>
    public const string Mx = "MX";

    /// <summary>A text record.</summary>
    public const string Txt = "TXT";

    /// <summary>A delegation to a nameserver.</summary>
    public const string Ns = "NS";

    /// <summary>A service locator; it has a priority.</summary>
    public const string Srv = "SRV";
}

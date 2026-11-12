namespace Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

/// <summary>
/// Why an answer of Name.am is not one the plugin may act on, although it arrived. The values start at 1 and 0 is not
/// valid.
/// </summary>
public enum NameAmUnexpectedKind
{
    /// <summary>The body is not the JSON shape the API documents.</summary>
    NotApi = 1,

    /// <summary>The answer is longer than the plugin reads.</summary>
    TooLarge = 2,

    /// <summary>The answer did not come from the host, scheme and port of the API address.</summary>
    WrongHost = 3,

    /// <summary>
    /// The status settles nothing for this call: a wrong route, a method or media type the service does not take, or a
    /// status the plugin does not know.
    /// </summary>
    UnexpectedStatus = 4,

    /// <summary>The answer to a purchase does not list the purchased item.</summary>
    NoProofOfPurchase = 5,

    /// <summary>The domain list never reached its last page.</summary>
    ListNeverEnds = 6,

    /// <summary>The domain is listed without an expiry although the host holds one.</summary>
    DomainShowsNoExpiry = 7,

    /// <summary>The domain is listed without the dates a WHOIS record needs.</summary>
    UnreadableWhois = 8,

    /// <summary>The zone holds a record that cannot be read, so rewriting it would lose that record.</summary>
    UnreadableZone = 9,
}

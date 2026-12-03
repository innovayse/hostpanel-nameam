namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>
/// The names of the members the readers look for in the JSON of Name.am, written once. Wire records that are sent to
/// Name.am keep the spelling in their own property names.
/// </summary>
internal static class NameAmMembers
{
    /// <summary>The access token of the sign in.</summary>
    public const string AccessToken = "accessToken";

    /// <summary>The authorization code of a domain.</summary>
    public const string TransferCode = "transferCode";

    /// <summary>The domains of one page of the list.</summary>
    public const string Docs = "docs";

    /// <summary>Whether another page of the list follows.</summary>
    public const string HasNextPage = "hasNextPage";

    /// <summary>How many pages the list has.</summary>
    public const string TotalPages = "totalPages";

    /// <summary>The name of a domain, or its first label when the suffix is listed apart.</summary>
    public const string Domain = "domain";

    /// <summary>The suffix of a domain.</summary>
    public const string Tld = "tld";

    /// <summary>Whether a name can be registered.</summary>
    public const string Available = "available";

    /// <summary>The status of a domain.</summary>
    public const string Status = "status";

    /// <summary>The date a domain was registered.</summary>
    public const string Registered = "registered";

    /// <summary>The date a domain expires.</summary>
    public const string Expiration = "expiration";

    /// <summary>The records of the zone of a domain.</summary>
    public const string Records = "records";

    /// <summary>The registrant contact of a domain.</summary>
    public const string RegistrantContacts = "registrantContacts";

    /// <summary>The first name of a contact.</summary>
    public const string FirstName = "firstName";

    /// <summary>The last name of a contact.</summary>
    public const string LastName = "lastName";

    /// <summary>The organisation of a contact.</summary>
    public const string Organization = "organization";

    /// <summary>The e-mail address of a contact.</summary>
    public const string Email = "email";

    /// <summary>The phone number of a contact.</summary>
    public const string Phone = "phone";

    /// <summary>The first address line of a contact.</summary>
    public const string Address1 = "address1";

    /// <summary>The second address line of a contact.</summary>
    public const string Address2 = "address2";

    /// <summary>The city of a contact.</summary>
    public const string City = "city";

    /// <summary>The state of a contact.</summary>
    public const string State = "state";

    /// <summary>The postal code of a contact.</summary>
    public const string Zip = "zip";

    /// <summary>The country of a contact.</summary>
    public const string Country = "country";

    /// <summary>The type of a zone record.</summary>
    public const string Type = "type";

    /// <summary>The content of a zone record.</summary>
    public const string Content = "content";

    /// <summary>The time to live of a zone record.</summary>
    public const string Ttl = "ttl";

    /// <summary>The priority of a zone record.</summary>
    public const string Priority = "priority";

    /// <summary>The name of a zone record, or of a product.</summary>
    public const string Name = "name";

    /// <summary>The plans of a product.</summary>
    public const string Plans = "plans";

    /// <summary>What a plan is for: register, transfer or renew.</summary>
    public const string Behavior = "behavior";

    /// <summary>The term of a plan, in years.</summary>
    public const string Duration = "duration";

    /// <summary>The price of a plan.</summary>
    public const string CurrentPrice = "currentPrice";

    /// <summary>The DNSSEC delegation signer records of a domain.</summary>
    public const string DnsSec = "dnsSec";

    /// <summary>The key tag of a DNSSEC record.</summary>
    public const string Tag = "tag";

    /// <summary>The algorithm number of a DNSSEC record.</summary>
    public const string Algorithm = "algorithm";

    /// <summary>The digest type number of a DNSSEC record.</summary>
    public const string DigestType = "digestType";

    /// <summary>The digest of a DNSSEC record.</summary>
    public const string Digest = "digest";

    /// <summary>Whether Name.am marks a name as a premium name.</summary>
    public const string Premium = "premium";

    /// <summary>Whether Name.am accepts a name as a domain name of its suffix.</summary>
    public const string Valid = "valid";

    /// <summary>The balance of the account, in the currency of the account.</summary>
    public const string Balance = "balance";

    /// <summary>The currency of the account.</summary>
    public const string Currency = "currency";

    /// <summary>The text of an error object.</summary>
    public const string Message = "message";

    /// <summary>The marker of an error object.</summary>
    public const string Error = "error";
}

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;

/// <summary>
/// The calls the plugin makes to Name.am, named for the log: a line says which call answered, never what was in it. The
/// values start at 1 and 0 is not valid.
/// </summary>
internal enum NameAmOperation
{
    /// <summary>The sign in.</summary>
    SignIn = 1,

    /// <summary>The availability check of a name.</summary>
    CheckAvailability = 2,

    /// <summary>One page of the domain list of the account.</summary>
    ListDomains = 3,

    /// <summary>A purchase of a registration, a transfer or a renewal.</summary>
    Purchase = 4,

    /// <summary>A change of a domain.</summary>
    UpdateDomain = 5,

    /// <summary>The read of an authorization code.</summary>
    ReadTransferCode = 6,

    /// <summary>The read of the product list.</summary>
    ReadProducts = 7,

    /// <summary>The read of the profile of the account, which proves that a credential is accepted.</summary>
    ReadAccount = 8,

    /// <summary>The read of the balance of the account, from its profile.</summary>
    ReadBalance = 9,
}

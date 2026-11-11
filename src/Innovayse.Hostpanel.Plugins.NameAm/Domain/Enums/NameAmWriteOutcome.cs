namespace Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

/// <summary>
/// How Name.am answered a call that buys or changes something. Only answers that settle what happened are outcomes: a
/// failure whose result is not known (a timeout, a server error, an answer that is not Name.am's API) is an exception
/// instead. The values start at 1 and 0 is not valid.
/// </summary>
public enum NameAmWriteOutcome
{
    /// <summary>Name.am did what was asked.</summary>
    Accepted = 1,

    /// <summary>Name.am holds no such domain. Only a change of a domain can say so.</summary>
    NotFound = 2,

    /// <summary>The account has too little balance. Only a purchase can say so.</summary>
    InsufficientFunds = 3,

    /// <summary>The name is taken, reserved or not offered. Only a purchase can say so.</summary>
    DomainUnavailable = 4,

    /// <summary>Name.am refused the account's right to do this.</summary>
    NotAuthorised = 5,

    /// <summary>Name.am turned the request down for a reason none of the other values names.</summary>
    Declined = 6,
}

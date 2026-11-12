namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;

/// <summary>
/// What an HTTP status of Name.am means for the plugin. The values start at 1 and 0 is not valid.
/// </summary>
internal enum NameAmStatusClass
{
    /// <summary>The call was accepted (2xx).</summary>
    Success = 1,

    /// <summary>The account may not do this (401 or 403).</summary>
    AccessDenied = 2,

    /// <summary>The account has too little balance (402).</summary>
    PaymentRequired = 3,

    /// <summary>The resource is not held (404). It can also be a wrong route, which only the call can tell.</summary>
    NotFound = 4,

    /// <summary>The request meets a state that does not allow it (409).</summary>
    Conflict = 5,

    /// <summary>The request body was turned down outright (400 or 422); nothing was processed.</summary>
    Rejected = 6,

    /// <summary>Name.am limited the rate of the calls (429).</summary>
    RateLimited = 7,

    /// <summary>Name.am gave up waiting for the request (408).</summary>
    TimedOut = 8,

    /// <summary>Name.am failed to serve the call (5xx).</summary>
    ServerError = 9,

    /// <summary>
    /// Any other status, among them the wrong route (405, 410, 415): it settles nothing, so the outcome is unknown.
    /// </summary>
    NotUnderstood = 10,
}

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

/// <summary>
/// Why Name.am gave no answer the plugin can act on, so whether the call took effect is not known. The values start at
/// 1 and 0 is not valid.
/// </summary>
public enum NameAmUnavailableKind
{
    /// <summary>Name.am limited the rate of the calls (429).</summary>
    RateLimited = 1,

    /// <summary>Name.am failed to serve the call (5xx).</summary>
    ServerError = 2,

    /// <summary>Name.am did not answer before the deadline, or answered a request timeout (408).</summary>
    Timeout = 3,

    /// <summary>The transport could not reach Name.am, or the answer broke off.</summary>
    Unreachable = 4,
}

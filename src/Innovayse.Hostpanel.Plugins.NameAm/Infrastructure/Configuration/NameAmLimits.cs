namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;

/// <summary>
/// The limits the plugin applies to what it reads from Name.am, so a service that misbehaves cannot hold a call.
/// </summary>
internal static class NameAmLimits
{
    /// <summary>
    /// The most bytes of one answer the plugin reads; a longer answer is not Name.am's. A page of the domain list is
    /// far below it.
    /// </summary>
    public const int MaxResponseBytes = 8 * 1024 * 1024;

    /// <summary>
    /// The most pages of the domain list one lookup reads before it gives up, so a list that never ends cannot hold a
    /// call forever.
    /// </summary>
    public const int MaxListPages = 500;

    /// <summary>The longest a whole call may take, from the request to the last byte of the answer.</summary>
    public static readonly TimeSpan ResponseDeadline = TimeSpan.FromSeconds(30);
}

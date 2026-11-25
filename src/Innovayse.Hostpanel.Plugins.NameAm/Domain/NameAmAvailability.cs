namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>What the availability check of Name.am says about one name.</summary>
/// <param name="IsAvailable">Whether Name.am says the name can be registered.</param>
/// <param name="IsPremium">Whether Name.am marks the name as a premium name, which costs more than the standard price.</param>
/// <param name="IsValid">Whether Name.am accepts the name as a domain name of its suffix.</param>
public sealed record NameAmAvailability(bool IsAvailable, bool IsPremium, bool IsValid)
{
    /// <summary>
    /// Gets the answer for a name the check does not mention: not available, and nothing else is known about it.
    /// </summary>
    public static NameAmAvailability NotOffered { get; } = new(false, false, true);
}

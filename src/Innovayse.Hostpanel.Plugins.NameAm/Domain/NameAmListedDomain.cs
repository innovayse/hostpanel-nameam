namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>A domain as one page of the account's domain list names it.</summary>
/// <param name="Name">The domain name in the normalized form the plugin works with.</param>
/// <param name="ExpiresAt">
/// When the registration ends, or <see langword="null"/> when Name.am did not say or the date could not be read.
/// </param>
public sealed record NameAmListedDomain(string Name, DateTimeOffset? ExpiresAt);

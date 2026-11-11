namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// A fully qualified domain name split the way Name.am addresses it: the first label and the suffix after it.
/// </summary>
/// <param name="Label">The first label, for example <c>example</c> of <c>example.co.uk</c>.</param>
/// <param name="Tld">The suffix after the first label, for example <c>co.uk</c>.</param>
public sealed record NameAmDomainName(string Label, string Tld)
{
    /// <summary>Gets the whole name, label and suffix joined by a dot.</summary>
    public string Full => $"{Label}.{Tld}";

    /// <summary>Splits a domain name.</summary>
    /// <param name="name">The name as the host stores it; may be absent or malformed.</param>
    /// <returns>
    /// The split name, or <see langword="null"/> when the text has no label and suffix, an empty label or white space.
    /// </returns>
    public static NameAmDomainName? Parse(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var labels = name.Trim().Split('.');
        if (labels.Length < 2 || labels.Any(label => label.Length == 0 || label.Any(char.IsWhiteSpace)))
        {
            return null;
        }

        return new NameAmDomainName(labels[0], string.Join('.', labels[1..]));
    }
}

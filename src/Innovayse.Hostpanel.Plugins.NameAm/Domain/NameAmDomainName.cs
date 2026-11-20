using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// A fully qualified domain name in the one form the plugin sends to Name.am and compares with its lists: lower case,
/// every label in its ASCII form (an Armenian label of the <c>.հայ</c> zone becomes its <c>xn--</c> form), split into
/// the first label and the suffix after it.
/// </summary>
/// <param name="Label">The first label, for example <c>example</c> of <c>example.co.uk</c>.</param>
/// <param name="Tld">The suffix after the first label, for example <c>co.uk</c>.</param>
public sealed record NameAmDomainName(string Label, string Tld)
{
    /// <summary>The longest label a domain name may have, in its ASCII form.</summary>
    public const int MaxLabelLength = 63;

    /// <summary>The longest whole name a domain may have, in its ASCII form.</summary>
    public const int MaxNameLength = 253;

    /// <summary>The character that separates the labels of a name.</summary>
    private const char LabelSeparator = '.';

    /// <summary>Gets the whole name, label and suffix joined by a dot.</summary>
    public string Full => $"{Label}.{Tld}";

    /// <summary>Normalizes and splits a domain name.</summary>
    /// <param name="name">The name as the host stores it; may be absent or malformed.</param>
    /// <returns>
    /// The split name, or <see langword="null"/> when the text is not a valid name with a label and a suffix, see
    /// <see cref="Normalize"/>.
    /// </returns>
    public static NameAmDomainName? Parse(string? name)
    {
        var normalized = Normalize(name);
        if (normalized is null)
        {
            return null;
        }

        var labels = normalized.Split(LabelSeparator);
        return labels.Length < 2
            ? null
            : new NameAmDomainName(labels[0], string.Join(LabelSeparator, labels[1..]));
    }

    /// <summary>
    /// Writes a name in the form the plugin compares and sends: trimmed, lower case, every label converted to ASCII.
    /// A label is valid when it is 1 to 63 characters of letters, digits and hyphens that neither starts nor ends with
    /// a hyphen, and the whole name is at most 253 characters.
    /// </summary>
    /// <param name="name">The name as the host or Name.am gives it; may be absent or malformed.</param>
    /// <returns>
    /// The normalized name, or <see langword="null"/> when the text is empty, has fewer than two labels, has an empty
    /// label, or has a label that breaks the rules above. The name is not asked to have a known suffix.
    /// </returns>
    public static string? Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var labels = name.Trim().ToLowerInvariant().Split(LabelSeparator);
        if (labels.Length < 2)
        {
            return null;
        }

        var ascii = new string[labels.Length];
        for (var index = 0; index < labels.Length; index++)
        {
            var label = ToAscii(labels[index]);
            if (label is null)
            {
                return null;
            }

            ascii[index] = label;
        }

        var joined = string.Join(LabelSeparator, ascii);
        return joined.Length > MaxNameLength ? null : joined;
    }

    /// <summary>Converts one label to its ASCII form and applies the label rules.</summary>
    /// <param name="label">The label, already in lower case.</param>
    /// <returns>The ASCII label, or <see langword="null"/> when it is empty or breaks the label rules.</returns>
    private static string? ToAscii(string label)
    {
        if (label.Length == 0)
        {
            return null;
        }

        // The standard ASCII rules refuse a hyphen at either end and any character but letters, digits and hyphens;
        // the mapping itself refuses a label longer than 63 characters once converted.
        var mapping = new IdnMapping { UseStd3AsciiRules = true };
        try
        {
            var ascii = mapping.GetAscii(label);
            return ascii.Length is > 0 and <= MaxLabelLength ? ascii : null;
        }
        catch (ArgumentException)
        {
            // The message of the mapping can quote the label, so it is not passed on; the label is simply not valid.
            return null;
        }
    }
}

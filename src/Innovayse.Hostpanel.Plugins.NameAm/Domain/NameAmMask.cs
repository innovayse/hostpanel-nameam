namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// The text a record prints in place of a secret or of personal data, so a log line or an exception message never
/// carries the value.
/// </summary>
public static class NameAmMask
{
    /// <summary>The text printed instead of the value.</summary>
    public const string Text = "***";
}

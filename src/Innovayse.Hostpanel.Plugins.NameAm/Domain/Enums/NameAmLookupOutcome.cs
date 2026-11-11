namespace Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

/// <summary>Whether Name.am holds the domain a read was about. The values start at 1 and 0 is not valid.</summary>
public enum NameAmLookupOutcome
{
    /// <summary>The domain is held and the read answered.</summary>
    Found = 1,

    /// <summary>Name.am holds no such domain.</summary>
    NotFound = 2,
}

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

/// <summary>What a Name.am cart item buys. The values start at 1 and 0 is not valid.</summary>
public enum NameAmPurchaseKind
{
    /// <summary>A new registration of a domain name.</summary>
    Registration = 1,

    /// <summary>An incoming transfer of a domain from another registrar.</summary>
    Transfer = 2,

    /// <summary>A renewal of a domain the account already holds.</summary>
    Renewal = 3,
}

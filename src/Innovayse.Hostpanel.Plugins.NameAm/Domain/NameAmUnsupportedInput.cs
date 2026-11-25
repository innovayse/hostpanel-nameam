namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// The input of a registration, a transfer or a contact change that Name.am has no known field for, so it is refused
/// and never dropped: a domain registered without what the registry asked for is not what was ordered. One check for
/// all three operations.
/// </summary>
public static class NameAmUnsupportedInput
{
    /// <summary>
    /// Tells whether the host asks for an extended attribute. No field of Name.am that carries registry attributes is
    /// documented, neither on the cart item nor on the change of a domain, so none is sent and the context is refused.
    /// </summary>
    /// <param name="extendedAttributes">The extended attributes of the context.</param>
    /// <returns><see langword="true"/> when the context must be refused.</returns>
    public static bool AsksForExtendedAttributes(IReadOnlyDictionary<string, string> extendedAttributes)
    {
        return extendedAttributes.Count > 0;
    }
}

using Xunit.Sdk;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// Turns a value a test expects to be there into one the compiler knows is there. A missing value fails the test with a
/// message, so no test needs the null-forgiving operator.
/// </summary>
public static class Presence
{
    /// <summary>The message of the failure a missing value gives.</summary>
    private const string Missing = "The test expected the value to be present, but it is absent.";

    /// <summary>Requires a reference value to be present.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value, which may be absent.</param>
    /// <returns>The value.</returns>
    public static T Present<T>(this T? value)
        where T : class
    {
        return value ?? throw new XunitException(Missing);
    }

    /// <summary>Requires a value of a value type to be present.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value, which may be absent.</param>
    /// <returns>The value.</returns>
    public static T Present<T>(this T? value)
        where T : struct
    {
        return value ?? throw new XunitException(Missing);
    }
}

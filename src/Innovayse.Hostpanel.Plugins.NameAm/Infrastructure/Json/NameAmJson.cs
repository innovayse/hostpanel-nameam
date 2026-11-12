using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>
/// The one place the JSON of Name.am is parsed and written, and the small readers every reply reader shares.
/// </summary>
internal static class NameAmJson
{
    /// <summary>The options of the bodies sent to Name.am: camel case names, absent members left out.</summary>
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Writes a body.</summary>
    /// <typeparam name="T">The wire shape.</typeparam>
    /// <param name="value">The value to write.</param>
    /// <returns>The JSON text; it can hold a secret, so it is never logged.</returns>
    public static string Write<T>(T value)
    {
        return JsonSerializer.Serialize(value, WriteOptions);
    }

    /// <summary>Parses a body.</summary>
    /// <param name="body">The response body.</param>
    /// <returns>The document; the caller disposes it.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">The body is empty or is not JSON.</exception>
    public static JsonDocument Parse(string body)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            // The parser's message can quote the body, so it is not passed on.
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.NotApi);
        }
    }

    /// <summary>
    /// Reads one string member of an object, treating an absent or non-string member as absent so a partly filled
    /// answer still maps.
    /// </summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is absent or not a string.</returns>
    public static string? ReadString(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var member)
            && member.ValueKind == JsonValueKind.String
                ? member.GetString()
                : null;
    }

    /// <summary>Reads one whole-number member of an object; it is the one number reader of the readers.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <param name="value">
    /// The number, or <see langword="null"/> when the member is absent or null, which is an optional member left out.
    /// </param>
    /// <returns>
    /// <see langword="false"/> when the member is present but is not a whole number that fits, which no reader may
    /// guess at; otherwise <see langword="true"/>.
    /// </returns>
    public static bool TryReadInt(JsonElement element, string name, out int? value)
    {
        value = null;
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var member)
            || member.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (member.ValueKind == JsonValueKind.Number && member.TryGetInt32(out var number))
        {
            value = number;
            return true;
        }

        return false;
    }

    /// <summary>Reads one whole-number member of an object, treating a member that cannot be read as absent.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>
    /// The number, or <see langword="null"/> when the member is absent, not a number, or not a whole number that fits.
    /// </returns>
    public static int? ReadInt(JsonElement element, string name)
    {
        return TryReadInt(element, name, out var number) ? number : null;
    }

    /// <summary>Reads one true or false member of an object.</summary>
    /// <param name="element">The element to read from.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The flag, or <see langword="null"/> when the member is absent or not a boolean.</returns>
    public static bool? ReadBool(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var member))
        {
            return null;
        }

        return member.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }
}

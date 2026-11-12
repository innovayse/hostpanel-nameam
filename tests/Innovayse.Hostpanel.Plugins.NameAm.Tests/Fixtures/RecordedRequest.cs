using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>A request the stand-in Name.am received.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Url">The absolute address the request was sent to.</param>
/// <param name="Path">The path of the address, with escapes kept.</param>
/// <param name="Query">The query of the address, with its question mark, or empty.</param>
/// <param name="Body">The body, or empty.</param>
/// <param name="Authorization">The authorization header as sent, or <see langword="null"/>.</param>
public sealed record RecordedRequest(
    string Method,
    string Url,
    string Path,
    string Query,
    string Body,
    string? Authorization)
{
    /// <summary>Gets the body parsed as JSON, or <see langword="null"/> when the request had none.</summary>
    public JsonNode? Json => string.IsNullOrEmpty(Body) ? null : JsonNode.Parse(Body);
}

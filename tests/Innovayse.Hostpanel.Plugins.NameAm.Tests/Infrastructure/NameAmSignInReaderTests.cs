using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>Reading the access token out of the answer to the sign in.</summary>
public sealed class NameAmSignInReaderTests
{
    /// <summary>Parses a sample answer.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The token the reader finds.</returns>
    private static string? Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        return NameAmSignInReader.ReadToken(document.RootElement);
    }

    /// <summary>A token is returned without the scheme word in front, whatever its case.</summary>
    /// <param name="json">The answer.</param>
    [Theory]
    [InlineData("""{"accessToken":"Bearer tok-1"}""")]
    [InlineData("""{"accessToken":"bearer tok-1"}""")]
    [InlineData("""{"accessToken":"  tok-1  "}""")]
    [InlineData("""{"accessToken":"tok-1"}""")]
    public void ReadToken_ReturnsTheBareToken(string json)
    {
        Read(json).Should().Be("tok-1");
    }

    /// <summary>An answer with no usable token is how Name.am answers an account it does not accept.</summary>
    /// <param name="json">The answer.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"accessToken":""}""")]
    [InlineData("""{"accessToken":"   "}""")]
    [InlineData("""{"accessToken":"Bearer "}""")]
    [InlineData("""{"accessToken":5}""")]
    [InlineData("[]")]
    public void ReadToken_WithoutAUsableToken_IsNull(string json)
    {
        Read(json).Should().BeNull();
    }
}

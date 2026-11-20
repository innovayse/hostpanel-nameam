using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>The one place the JSON of Name.am is written and parsed, and the small readers the others share.</summary>
public sealed class NameAmJsonTests
{
    /// <summary>A shape with a present and an absent member, written to test the write options.</summary>
    /// <param name="FirstName">A member that is set.</param>
    /// <param name="Absent">A member that is left out.</param>
    private sealed record Sample(string FirstName, string? Absent);

    /// <summary>Parses a sample object.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The root element, which is cloned so it outlives the document.</returns>
    private static JsonElement Root(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>A body is written with camel case names and without the members that are absent.</summary>
    [Fact]
    public void Write_UsesCamelCaseAndLeavesAbsentMembersOut()
    {
        NameAmJson.Write(new Sample("Ani", null)).Should().Be("""{"firstName":"Ani"}""");
    }

    /// <summary>A body that is not JSON throws without quoting what it held.</summary>
    [Fact]
    public void Parse_WithABodyThatIsNotJson_ThrowsWithoutTheBody()
    {
        var act = () => NameAmJson.Parse("<html>secret-body</html>");

        var thrown = act.Should().ThrowExactly<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
        thrown.Which.Message.Should().NotContain("secret-body");
    }

    /// <summary>An empty body is not JSON either.</summary>
    [Fact]
    public void Parse_WithAnEmptyBody_Throws()
    {
        var act = () => NameAmJson.Parse(string.Empty);

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>();
    }

    /// <summary>A string member is read; an absent member, another type and a non object are absent.</summary>
    [Fact]
    public void ReadString_ReadsOnlyAStringMemberOfAnObject()
    {
        var root = Root("""{"a":"text","b":5,"c":null}""");

        NameAmJson.ReadString(root, "a").Should().Be("text");
        NameAmJson.ReadString(root, "b").Should().BeNull();
        NameAmJson.ReadString(root, "c").Should().BeNull();
        NameAmJson.ReadString(root, "missing").Should().BeNull();
        NameAmJson.ReadString(Root("[]"), "a").Should().BeNull();
    }

    /// <summary>A whole number is read, an absent or null member is an optional member left out.</summary>
    [Fact]
    public void TryReadInt_ReadsAWholeNumber_AndLetsAnOptionalMemberBeAbsent()
    {
        var root = Root("""{"a":7,"n":null}""");

        NameAmJson.TryReadInt(root, "a", out var number).Should().BeTrue();
        number.Should().Be(7);
        NameAmJson.TryReadInt(root, "n", out var none).Should().BeTrue();
        none.Should().BeNull();
        NameAmJson.TryReadInt(root, "missing", out var absent).Should().BeTrue();
        absent.Should().BeNull();
    }

    /// <summary>A member that is present but is not a whole number that fits is never guessed at.</summary>
    /// <param name="json">The object.</param>
    [Theory]
    [InlineData("""{"a":"7"}""")]
    [InlineData("""{"a":7.5}""")]
    [InlineData("""{"a":99999999999}""")]
    [InlineData("""{"a":true}""")]
    public void TryReadInt_WithAMemberThatIsNotAWholeNumber_IsFalse(string json)
    {
        var root = Root(json);

        NameAmJson.TryReadInt(root, "a", out var value).Should().BeFalse();
        value.Should().BeNull();
        NameAmJson.ReadInt(root, "a").Should().BeNull();
    }

    /// <summary>A true or false member is read; anything else is absent.</summary>
    [Fact]
    public void ReadBool_ReadsOnlyABooleanMember()
    {
        var root = Root("""{"t":true,"f":false,"s":"true","n":1}""");

        NameAmJson.ReadBool(root, "t").Should().BeTrue();
        NameAmJson.ReadBool(root, "f").Should().BeFalse();
        NameAmJson.ReadBool(root, "s").Should().BeNull();
        NameAmJson.ReadBool(root, "n").Should().BeNull();
        NameAmJson.ReadBool(root, "missing").Should().BeNull();
        NameAmJson.ReadBool(Root("[]"), "t").Should().BeNull();
    }
}

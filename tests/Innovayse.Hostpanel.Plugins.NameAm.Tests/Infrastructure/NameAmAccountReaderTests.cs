using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>Reading the balance out of the profile of the account.</summary>
public sealed class NameAmAccountReaderTests
{
    /// <summary>A balance with its currency is read exactly, and the currency is written in upper case.</summary>
    [Fact]
    public void ReadBalance_ReadsTheAmountExactly_AndUpperCasesTheCurrency()
    {
        using var document = JsonDocument.Parse("""{"balance":12.35,"currency":" amd "}""");

        var balance = NameAmAccountReader.ReadBalance(document.RootElement);

        balance.Present().Currency.Should().Be("AMD");
        balance.Present().Amount.Should().Be(12.35m);
    }

    /// <summary>A profile without a usable balance or currency is not read, and nothing is guessed.</summary>
    /// <param name="json">The profile.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"balance":5}""")]
    [InlineData("""{"currency":"AMD"}""")]
    [InlineData("""{"balance":"5","currency":"AMD"}""")]
    [InlineData("""{"balance":null,"currency":"AMD"}""")]
    [InlineData("""{"balance":-0.01,"currency":"AMD"}""")]
    [InlineData("""{"balance":5,"currency":"AMDX"}""")]
    [InlineData("""{"balance":5,"currency":7}""")]
    public void ReadBalance_WithoutAUsableBalance_IsNull(string json)
    {
        using var document = JsonDocument.Parse(json);

        NameAmAccountReader.ReadBalance(document.RootElement).Should().BeNull();
    }
}

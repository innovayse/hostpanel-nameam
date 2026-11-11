using System.Net;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// Turning the answers to a purchase and to a change into outcomes: only an answer that settles the matter becomes one.
/// </summary>
public sealed class NameAmWriteReaderTests
{
    /// <summary>The statuses that settle a purchase read as their cause.</summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">The expected outcome.</param>
    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired, NameAmWriteOutcome.InsufficientFunds)]
    [InlineData(HttpStatusCode.Conflict, NameAmWriteOutcome.DomainUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized, NameAmWriteOutcome.NotAuthorised)]
    [InlineData(HttpStatusCode.Forbidden, NameAmWriteOutcome.NotAuthorised)]
    [InlineData(HttpStatusCode.BadRequest, NameAmWriteOutcome.Declined)]
    [InlineData(HttpStatusCode.UnprocessableEntity, NameAmWriteOutcome.Declined)]
    public void ReadPurchase_ReadsASettlingStatus(HttpStatusCode status, NameAmWriteOutcome expected)
    {
        NameAmWriteReader.ReadPurchase(new NameAmReply(status, "{}")).Should().Be(expected);
    }

    /// <summary>
    /// The statuses that leave the outcome unknown throw, so a possibly placed order is never refused.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public void ReadPurchase_WithAStatusThatSettlesNothing_Throws(HttpStatusCode status)
    {
        var act = () => NameAmWriteReader.ReadPurchase(new NameAmReply(status, "{}"));

        act.Should().Throw<HttpRequestException>().Which.StatusCode.Should().Be(status);
    }

    /// <summary>
    /// A list of purchased items is accepted. An error object is declined whatever it says: only its presence is read,
    /// never its words, so no wording changes the outcome.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="expected">The expected outcome.</param>
    [Theory]
    [InlineData("""[{"domain":"example.am"}]""", NameAmWriteOutcome.Accepted)]
    [InlineData("""{"message":"The name is not available"}""", NameAmWriteOutcome.Declined)]
    [InlineData("""{"error":"Domain already registered"}""", NameAmWriteOutcome.Declined)]
    [InlineData("""{"error":{"message":"Insufficient balance"}}""", NameAmWriteOutcome.Declined)]
    [InlineData("""{"message":"Something else"}""", NameAmWriteOutcome.Declined)]
    public void ReadPurchase_ReadsTheBody(string body, NameAmWriteOutcome expected)
    {
        NameAmWriteReader.ReadPurchase(new NameAmReply(HttpStatusCode.OK, body)).Should().Be(expected);
    }

    /// <summary>A body that proves no purchase, or is not JSON, throws without repeating the body.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("[]")]
    [InlineData("""{"success":true}""")]
    [InlineData("<html>secret-page-text</html>")]
    [InlineData("")]
    public void ReadPurchase_WithABodyThatProvesNothing_ThrowsAFixedPhrase(string body)
    {
        var act = () => NameAmWriteReader.ReadPurchase(new NameAmReply(HttpStatusCode.OK, body));

        act.Should().Throw<InvalidOperationException>().Which.Message.Should().NotContain("secret-page-text")
            .And.NotContain("success");
    }

    /// <summary>
    /// A change reads as accepted for a JSON success, not found for 404, and refused for the statuses that settle it.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">The expected outcome.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK, NameAmWriteOutcome.Accepted)]
    [InlineData(HttpStatusCode.NotFound, NameAmWriteOutcome.NotFound)]
    [InlineData(HttpStatusCode.Forbidden, NameAmWriteOutcome.NotAuthorised)]
    [InlineData(HttpStatusCode.BadRequest, NameAmWriteOutcome.Declined)]
    public void ReadUpdate_ReadsTheStatus(HttpStatusCode status, NameAmWriteOutcome expected)
    {
        NameAmWriteReader.ReadUpdate(new NameAmReply(status, "{}")).Should().Be(expected);
    }

    /// <summary>A change that answers a server error or a body that is not JSON throws.</summary>
    [Fact]
    public void ReadUpdate_WithAnUnknownOutcome_Throws()
    {
        var serverError = () => NameAmWriteReader.ReadUpdate(new NameAmReply(HttpStatusCode.InternalServerError, "{}"));
        var notJson = () => NameAmWriteReader.ReadUpdate(new NameAmReply(HttpStatusCode.OK, "<html></html>"));

        serverError.Should().Throw<HttpRequestException>();
        notJson.Should().Throw<InvalidOperationException>();
    }
}

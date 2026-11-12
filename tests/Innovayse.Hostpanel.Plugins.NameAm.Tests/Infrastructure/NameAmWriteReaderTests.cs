using System.Net;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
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
    /// The statuses that leave the outcome unknown, or name a wrong route, throw with the status and nothing Name.am
    /// said, so a possibly placed order is never refused.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    [InlineData(HttpStatusCode.NotAcceptable)]
    [InlineData(HttpStatusCode.MovedPermanently)]
    public void ReadPurchase_WithAStatusThatSettlesNothing_Throws(HttpStatusCode status)
    {
        var act = () => NameAmWriteReader.ReadPurchase(new NameAmReply(status, "secret-body-text"));

        var thrown = act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which;
        thrown.Kind.Should().Be(NameAmUnexpectedKind.UnexpectedStatus);
        thrown.Status.Should().Be((int)status);
        thrown.Message.Should().NotContain("secret-body-text");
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
    /// <param name="kind">The kind of failure the exception names.</param>
    [Theory]
    [InlineData("[]", NameAmUnexpectedKind.NoProofOfPurchase)]
    [InlineData("""{"success":true}""", NameAmUnexpectedKind.NoProofOfPurchase)]
    [InlineData("<html>secret-page-text</html>", NameAmUnexpectedKind.NotApi)]
    [InlineData("", NameAmUnexpectedKind.NotApi)]
    public void ReadPurchase_WithABodyThatProvesNothing_ThrowsAFixedPhrase(string body, NameAmUnexpectedKind kind)
    {
        var act = () => NameAmWriteReader.ReadPurchase(new NameAmReply(HttpStatusCode.OK, body));

        var thrown = act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which;
        thrown.Kind.Should().Be(kind);
        thrown.Message.Should().NotContain("secret-page-text").And.NotContain("success");
    }

    /// <summary>
    /// A change reads as accepted for a JSON object, not found for 404, and refused for the statuses that settle it:
    /// 401 and 403 are not authorised, 400, 402, 409 and 422 are declined.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">The expected outcome.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK, NameAmWriteOutcome.Accepted)]
    [InlineData(HttpStatusCode.NotFound, NameAmWriteOutcome.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized, NameAmWriteOutcome.NotAuthorised)]
    [InlineData(HttpStatusCode.Forbidden, NameAmWriteOutcome.NotAuthorised)]
    [InlineData(HttpStatusCode.BadRequest, NameAmWriteOutcome.Declined)]
    [InlineData(HttpStatusCode.UnprocessableEntity, NameAmWriteOutcome.Declined)]
    [InlineData(HttpStatusCode.PaymentRequired, NameAmWriteOutcome.Declined)]
    [InlineData(HttpStatusCode.Conflict, NameAmWriteOutcome.Declined)]
    public void ReadUpdate_ReadsTheStatus(HttpStatusCode status, NameAmWriteOutcome expected)
    {
        NameAmWriteReader.ReadUpdate(new NameAmReply(status, "{}")).Should().Be(expected);
    }

    /// <summary>
    /// A 200 answer that holds an error object is a refusal, as it is for a purchase, and its words are never read.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("""{"message":"Domain is locked"}""")]
    [InlineData("""{"error":"Not allowed"}""")]
    [InlineData("""{"error":{"message":"Invalid nameserver"}}""")]
    public void ReadUpdate_WithAnErrorObject_IsDeclined(string body)
    {
        NameAmWriteReader.ReadUpdate(new NameAmReply(HttpStatusCode.OK, body)).Should().Be(NameAmWriteOutcome.Declined);
    }

    /// <summary>
    /// A 200 answer that is not an object proves no change: null, a string, a number and a list are some other service,
    /// so they throw instead of reading as accepted.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("\"done\"")]
    [InlineData("42")]
    [InlineData("[]")]
    public void ReadUpdate_WithAnAnswerThatIsNotAnObject_Throws(string body)
    {
        var act = () => NameAmWriteReader.ReadUpdate(new NameAmReply(HttpStatusCode.OK, body));

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>A change that answers a status that settles nothing, or a body that is not JSON, throws.</summary>
    [Fact]
    public void ReadUpdate_WithAnUnknownOutcome_Throws()
    {
        var serverError = () => NameAmWriteReader.ReadUpdate(new NameAmReply(HttpStatusCode.InternalServerError, "{}"));
        var wrongRoute = () => NameAmWriteReader.ReadUpdate(new NameAmReply(HttpStatusCode.MethodNotAllowed, "{}"));
        var notJson = () => NameAmWriteReader.ReadUpdate(new NameAmReply(HttpStatusCode.OK, "<html></html>"));

        serverError.Should().ThrowExactly<NameAmUnexpectedReplyException>()
            .Which.Kind.Should().Be(NameAmUnexpectedKind.UnexpectedStatus);
        wrongRoute.Should().ThrowExactly<NameAmUnexpectedReplyException>()
            .Which.Kind.Should().Be(NameAmUnexpectedKind.UnexpectedStatus);
        notJson.Should().ThrowExactly<NameAmUnexpectedReplyException>()
            .Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }
}

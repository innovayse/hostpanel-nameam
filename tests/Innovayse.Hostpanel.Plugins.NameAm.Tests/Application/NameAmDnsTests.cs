using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The DNS operations, against the stand-in Name.am. Name.am has no call for a single record, so a change writes the
/// whole zone back: these tests pin that the records the plugin did not touch survive, and that a zone it cannot read
/// is never written.
/// </summary>
public sealed class NameAmDnsTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Builds a harness whose sample domain has a zone with a type the host has no value for.</summary>
    /// <returns>The harness.</returns>
    private static NameAmHarness HarnessWithZone()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName).Records =
        [
            StubDomain.Record("A", "www", "192.0.2.1", 300, null),
            StubDomain.Record("MX", "@", "mail.example.test", 3600, 10),
            StubDomain.Record("CAA", "@", "0 issue \"ca.example.test\"", 3600, null),
        ];
        return harness;
    }

    /// <summary>Builds the context that adds a record to the sample domain.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The context.</returns>
    private static RegistrarDnsRecordContext Adding(RegistrarDnsRecord record)
    {
        return new RegistrarDnsRecordContext(NameAmSamples.Connection(), NameAmSamples.Domain, record);
    }

    /// <summary>Builds the context that changes a record of the sample domain.</summary>
    /// <param name="current">The record as it is now.</param>
    /// <param name="updated">The content it should have.</param>
    /// <returns>The context.</returns>
    private static RegistrarDnsRecordUpdateContext Updating(RegistrarDnsRecord current, RegistrarDnsRecord updated)
    {
        return new RegistrarDnsRecordUpdateContext(NameAmSamples.Connection(), NameAmSamples.Domain, current, updated);
    }

    /// <summary>Builds the context that removes a record from the sample domain.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The context.</returns>
    private static RegistrarDnsRecordRemovalContext Removing(RegistrarDnsRecord record)
    {
        return new RegistrarDnsRecordRemovalContext(NameAmSamples.Connection(), NameAmSamples.Domain, record);
    }

    /// <summary>Finds the one zone write the plugin sent.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The body of the write.</returns>
    private static JsonNode WriteBody(NameAmHarness harness)
    {
        return harness.Server.Requests.Single(request => request.Method == "PUT").Json.Present();
    }

    /// <summary>Reads the records of the one zone write the plugin sent.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The type, host, value and time to live of each record, in order.</returns>
    private static IReadOnlyList<(string Type, string Host, string Value, int Ttl)> Written(NameAmHarness harness)
    {
        var records = WriteBody(harness)["records"].Present().AsArray();
        return records.Select(ReadWritten).ToList();
    }

    /// <summary>Reads one record of a zone write.</summary>
    /// <param name="record">The record as sent.</param>
    /// <returns>The type, host, value and time to live.</returns>
    private static (string Type, string Host, string Value, int Ttl) ReadWritten(JsonNode? record)
    {
        var written = record.Present();
        return (
            (string?)written["type"] ?? string.Empty,
            (string?)written["name"] ?? string.Empty,
            (string?)written["content"] ?? string.Empty,
            (int?)written["ttl"] ?? 0);
    }

    /// <summary>
    /// The records of a type the host knows are listed with no registrar side id, and the others are left out of the
    /// list but stay in the zone.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetDnsRecords_ListsTheKnownTypes()
    {
        var harness = HarnessWithZone();

        var result = await harness.Plugin.GetDnsRecordsAsync(NameAmSamples.DomainContext(), Ct);

        var web = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 300, null);
        var mail = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test", 3600, 10);
        result.Value.Present().Should().Equal(web, mail);
    }

    /// <summary>A domain the account does not hold has no records to list.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetDnsRecords_OfAnUnknownDomain_IsNotFound()
    {
        var harness = HarnessWithZone();

        var result = await harness.Plugin.GetDnsRecordsAsync(NameAmSamples.DomainContext("ghost.am"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// Adding a record writes the whole zone: every record read comes back, the unknown type included, each as a
    /// create.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddDnsRecord_WritesTheWholeZoneAndKeepsWhatItDidNotTouch()
    {
        var harness = HarnessWithZone();
        var record = NameAmSamples.Record(RegistrarDnsRecordType.Txt, "@", "hello");

        var result = await harness.Plugin.AddDnsRecordAsync(Adding(record), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        Written(harness).Select(written => written.Type).Should().Equal("A", "MX", "CAA", "TXT");
        var written = WriteBody(harness)["records"].Present().AsArray();
        var actions = written.Select(item => (string?)item.Present()["action"]);
        actions.Should().OnlyContain(action => action == "CREATE");
    }

    /// <summary>
    /// A record without a priority is sent with the priority key as null, because the API expects the key.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddDnsRecord_SendsTheNullPriorityKey()
    {
        var harness = HarnessWithZone();
        var record = NameAmSamples.Record(RegistrarDnsRecordType.Txt, "@", "hello");

        await harness.Plugin.AddDnsRecordAsync(Adding(record), Ct);

        harness.Server.Requests.Single(request => request.Method == "PUT").Body.Should().Contain("\"priority\":null");
    }

    /// <summary>A record that is not complete is refused without a request.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddDnsRecord_WithAnIncompleteRecord_IsRefusedAndSendsNothing()
    {
        var harness = HarnessWithZone();
        var noPriority = NameAmSamples.Record(RegistrarDnsRecordType.Mx, "@", "mail2.example.test");

        var result = await harness.Plugin.AddDnsRecordAsync(Adding(noPriority), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.DnsRecordInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A zone with a record that cannot be read, or that the list leaves out, is never written back, because the write
    /// would lose records.
    /// </summary>
    /// <param name="omitList">
    /// Whether the list leaves the records out; otherwise it holds a record without a value.
    /// </param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddDnsRecord_WhenTheZoneCannotBeReadSafely_ThrowsAndWritesNothing(bool omitList)
    {
        var harness = new NameAmHarness();
        var unreadable = new List<JsonObject> { StubDomain.Record("A", "www", string.Empty, 300, null) };
        harness.Server.AddDomain(NameAmSamples.DomainName).Records = omitList ? null : unreadable;
        var record = NameAmSamples.Record(RegistrarDnsRecordType.Txt, "@", "hello");

        var act = () => harness.Plugin.AddDnsRecordAsync(Adding(record), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnreadableZone);
        harness.Server.Requests.Should().NotContain(request => request.Method == "PUT");
    }

    /// <summary>An update replaces the record in place and leaves the others as they were.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdateDnsRecord_ReplacesTheRecordInPlace()
    {
        var harness = HarnessWithZone();
        var current = NameAmSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var updated = NameAmSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.9", 900);

        var result = await harness.Plugin.UpdateDnsRecordAsync(Updating(current, updated), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        Written(harness).Should().Equal(
            ("A", "www", "192.0.2.9", 900),
            ("MX", "@", "mail.example.test", 3600),
            ("CAA", "@", "0 issue \"ca.example.test\"", 3600));
    }

    /// <summary>
    /// An update of a record that is in the zone neither as the current nor as the updated content is not found.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdateDnsRecord_OfAMissingRecord_IsNotFound()
    {
        var harness = HarnessWithZone();
        var current = NameAmSamples.Record(RegistrarDnsRecordType.A, "gone", "192.0.2.5");
        var updated = NameAmSamples.Record(RegistrarDnsRecordType.A, "gone", "192.0.2.6");

        var result = await harness.Plugin.UpdateDnsRecordAsync(Updating(current, updated), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.Requests.Should().NotContain(request => request.Method == "PUT");
    }

    /// <summary>
    /// A delete removes the record, keeps the others, and a delete of a record that is gone is already applied and
    /// writes nothing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteDnsRecord_RemovesTheRecordAndToleratesARepeat()
    {
        var harness = HarnessWithZone();
        var mail = NameAmSamples.Record(RegistrarDnsRecordType.Mx, "@", "mail.example.test", 3600, 10);

        var first = await harness.Plugin.DeleteDnsRecordAsync(Removing(mail), Ct);
        var second = await harness.Plugin.DeleteDnsRecordAsync(Removing(mail), Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Requests.Count(request => request.Method == "PUT").Should().Be(1);
        var remaining = harness.Server.Find(NameAmSamples.DomainName).Present().Records.Present();
        remaining.Select(record => (string?)record["type"]).Should().Equal("A", "CAA");
    }

    /// <summary>A delete on a domain the account does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteDnsRecord_OfAnUnknownDomain_IsNotFound()
    {
        var harness = HarnessWithZone();
        var record = NameAmSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var ghost = new RegistrarDomain("ghost.am", "ghost.am");
        var context = new RegistrarDnsRecordRemovalContext(NameAmSamples.Connection(), ghost, record);

        var result = await harness.Plugin.DeleteDnsRecordAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }
}

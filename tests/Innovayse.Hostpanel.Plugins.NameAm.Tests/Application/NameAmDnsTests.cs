using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The DNS operations, against the stand-in Name.am. Name.am has no call for a single record, so a change writes the
/// whole zone back: these tests pin that the records the plugin did not touch survive, and that a zone it cannot read
/// is never written.
/// </summary>
public sealed class NameAmDnsTests
{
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

    /// <summary>Finds the one zone write the plugin sent.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The records of the body.</returns>
    private static IReadOnlyList<(string Type, string Host, string Value, int Ttl)> Written(NameAmHarness harness)
    {
        var body = harness.Server.Requests.Single(request => request.Method == "PUT").Json!;
        return body["records"]!.AsArray()
            .Select(record => ((string)record!["type"]!, (string)record["name"]!, (string)record["content"]!,
                (int)record["ttl"]!))
            .ToList();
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

        var result = await harness.Plugin.GetDnsRecordsAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        result.Value!.Should().HaveCount(2);
        result.Value![0].Should().Be(new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 300,
            null));
        result.Value[1].Should().Be(new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.test",
            3600, 10));
    }

    /// <summary>A domain the account does not hold has no records to list.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetDnsRecords_OfAnUnknownDomain_IsNotFound()
    {
        var harness = HarnessWithZone();

        var result = await harness.Plugin.GetDnsRecordsAsync(NameAmSamples.DomainContext("ghost.am"),
            CancellationToken.None);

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

        var result = await harness.Plugin.AddDnsRecordAsync(new RegistrarDnsRecordContext(NameAmSamples.Connection(),
            NameAmSamples.Domain, record), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        Written(harness).Select(written => written.Type).Should().Equal("A", "MX", "CAA", "TXT");
        var body = harness.Server.Requests.Single(request => request.Method == "PUT").Json!;
        body["records"]!.AsArray().Should().OnlyContain(item => (string?)item!["action"] == "CREATE");
    }

    /// <summary>
    /// A record without a priority is sent with the priority key as null, because the API expects the key.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddDnsRecord_SendsTheNullPriorityKey()
    {
        var harness = HarnessWithZone();

        await harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(NameAmSamples.Connection(), NameAmSamples.Domain,
                NameAmSamples.Record(RegistrarDnsRecordType.Txt, "@", "hello")),
            CancellationToken.None);

        harness.Server.Requests.Single(request => request.Method == "PUT").Body.Should().Contain("\"priority\":null");
    }

    /// <summary>A record that is not complete is refused without a request.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AddDnsRecord_WithAnIncompleteRecord_IsRefusedAndSendsNothing()
    {
        var harness = HarnessWithZone();
        var noPriority = NameAmSamples.Record(RegistrarDnsRecordType.Mx, "@", "mail2.example.test");

        var result = await harness.Plugin.AddDnsRecordAsync(new RegistrarDnsRecordContext(NameAmSamples.Connection(),
            NameAmSamples.Domain, noPriority), CancellationToken.None);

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
        harness.Server.AddDomain(NameAmSamples.DomainName).Records = omitList
            ? null
            : new List<System.Text.Json.Nodes.JsonObject> { StubDomain.Record("A", "www", string.Empty, 300, null) };

        var act = () => harness.Plugin.AddDnsRecordAsync(
            new RegistrarDnsRecordContext(NameAmSamples.Connection(), NameAmSamples.Domain,
                NameAmSamples.Record(RegistrarDnsRecordType.Txt, "@", "hello")),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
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

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(NameAmSamples.Connection(), NameAmSamples.Domain, current, updated),
                CancellationToken.None);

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

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(NameAmSamples.Connection(), NameAmSamples.Domain, current, updated),
                CancellationToken.None);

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
        var context = new RegistrarDnsRecordRemovalContext(
            NameAmSamples.Connection(), NameAmSamples.Domain, NameAmSamples.Record(RegistrarDnsRecordType.Mx, "@",
                "mail.example.test", 3600, 10));

        var first = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);
        var second = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        second.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Requests.Count(request => request.Method == "PUT").Should().Be(1);
        harness.Server.Find(NameAmSamples.DomainName)!.Records!.Select(record => (string)record["type"]!).Should()
            .Equal("A", "CAA");
    }

    /// <summary>A delete on a domain the account does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DeleteDnsRecord_OfAnUnknownDomain_IsNotFound()
    {
        var harness = HarnessWithZone();
        var context = new RegistrarDnsRecordRemovalContext(
            NameAmSamples.Connection(), new RegistrarDomain("ghost.am", "ghost.am"),
                NameAmSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"));

        var result = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }
}

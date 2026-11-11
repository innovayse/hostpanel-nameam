using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>The edits of a DNS zone: how a record is told from another and what each edit leaves alone.</summary>
public sealed class NameAmZoneTests
{
    /// <summary>The record the zones of these tests hold.</summary>
    private static readonly NameAmZoneRecord Web = new("A", "www", "192.0.2.1", 300, null);

    /// <summary>A record of a type the host has no value for.</summary>
    private static readonly NameAmZoneRecord Caa = new("CAA", "@", "0 issue ca", 3600, null);

    /// <summary>
    /// Two records are the same record when type, host and value agree,
    /// whatever the case of the type and host and the time to live.
    /// </summary>
    [Fact]
    public void IsSameRecord_IgnoresTheCaseOfTypeAndHostAndTheTimeToLive()
    {
        Web.IsSameRecord(new NameAmZoneRecord("a", "WWW", "192.0.2.1", 900, null)).Should().BeTrue();
        Web.IsSameRecord(new NameAmZoneRecord("A", "www", "192.0.2.2", 300, null)).Should().BeFalse();
        var upper = new NameAmZoneRecord("TXT", "@", "Hello", 300, null);
        var lower = new NameAmZoneRecord("TXT", "@", "hello", 300, null);
        upper.IsSameRecord(lower).Should().BeFalse();
    }

    /// <summary>The same content needs the same time to live and priority too.</summary>
    [Fact]
    public void HasSameContent_NeedsTheSameTimeToLiveAndPriority()
    {
        Web.HasSameContent(Web with { }).Should().BeTrue();
        Web.HasSameContent(Web with { Ttl = 600 }).Should().BeFalse();
        Web.HasSameContent(Web with { Priority = 5 }).Should().BeFalse();
    }

    /// <summary>
    /// A record is valid with a type, host, value and non-negative time to live, and a priority where its type has one.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The host.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority.</param>
    /// <param name="valid">Whether the record is valid.</param>
    [Theory]
    [InlineData("A", "www", "192.0.2.1", 300, null, true)]
    [InlineData("MX", "@", "mail.example.test", 300, 10, true)]
    [InlineData("srv", "_sip", "sip.example.test", 300, 0, true)]
    [InlineData("MX", "@", "mail.example.test", 300, null, false)]
    [InlineData("A", "www", "192.0.2.1", -1, null, false)]
    [InlineData("A", "www", "192.0.2.1", 300, -1, false)]
    [InlineData("", "www", "192.0.2.1", 300, null, false)]
    [InlineData("A", " ", "192.0.2.1", 300, null, false)]
    [InlineData("A", "www", " ", 300, null, false)]
    public void IsValid_ChecksTheRequiredParts(
        string type,
        string host,
        string value,
        int ttl,
        int? priority,
        bool valid)
    {
        new NameAmZoneRecord(type, host, value, ttl, priority).IsValid().Should().Be(valid);
    }

    /// <summary>An added record goes last and the original zone is unchanged.</summary>
    [Fact]
    public void Adding_AppendsWithoutChangingTheOriginal()
    {
        var zone = new NameAmZone([Web, Caa]);
        var added = new NameAmZoneRecord("TXT", "@", "hello", 300, null);

        var result = zone.Adding(added);

        result.Records.Should().Equal(Web, Caa, added);
        zone.Records.Should().Equal(Web, Caa);
    }

    /// <summary>A replacement keeps the position of the record and drops a repeat of the old one.</summary>
    [Fact]
    public void Replacing_KeepsThePositionAndDropsARepeat()
    {
        var zone = new NameAmZone([Web, Caa, Web with { Ttl = 900 }]);
        var updated = new NameAmZoneRecord("A", "www", "192.0.2.9", 60, null);

        zone.Replacing(Web, updated).Records.Should().Equal(updated, Caa);
    }

    /// <summary>A removal drops every record that matches and keeps the others, the unknown types included.</summary>
    [Fact]
    public void Removing_DropsEveryMatchAndKeepsTheRest()
    {
        var zone = new NameAmZone([Web, Caa, Web with { Ttl = 900 }]);

        zone.Removing(Web).Records.Should().Equal(Caa);
        zone.Contains(Web).Should().BeTrue();
        zone.ContainsContent(Web with { Ttl = 1 }).Should().BeFalse();
        zone.ContainsContent(Web with { Ttl = 900 }).Should().BeTrue();
    }
}

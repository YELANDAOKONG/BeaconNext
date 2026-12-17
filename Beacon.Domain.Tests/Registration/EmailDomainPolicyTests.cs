using Xunit;

using Beacon.Domain.Accounts.Identifiers;
using Beacon.Domain.Registration;

namespace Beacon.Domain.Tests.Registration;

public sealed class EmailDomainPolicyTests
{
    private static readonly EmailAddress Address = new("alice@example.org");

    [Fact]
    public void EmptyAllowlist_RejectsAllOnlyWhenEnabled()
    {
        Assert.True(new EmailDomainPolicy().Allows(Address));
        Assert.True(new EmailDomainPolicy(blocklist: []).Allows(Address));
        Assert.False(new EmailDomainPolicy(allowlist: []).Allows(Address));
    }

    [Theory]
    [InlineData("EXAMPLE.org", true, false)]
    [InlineData("A.example.org", false, true)]
    [InlineData("a.B.example.org", false, true)]
    [InlineData("notexample.org", false, false)]
    [InlineData("example.org.net", false, false)]
    public void DomainRules_RespectLabelBoundaries(string domain, bool exact, bool wildcard)
    {
        var address = new EmailAddress($"alice@{domain}");
        Assert.Equal(exact, new EmailDomainPolicy([EmailDomainRule.Domain("example.org")]).Allows(address));
        Assert.Equal(wildcard, new EmailDomainPolicy([EmailDomainRule.Domain("*.EXAMPLE.org")]).Allows(address));
    }

    [Fact]
    public void Blocklist_OverridesAllowlistAndMatchesOnlyDomain()
    {
        var policy = new EmailDomainPolicy(
            allowlist: [EmailDomainRule.Domain("*.example.org")],
            blocklist: [EmailDomainRule.RegularExpression(@"^blocked\d+\.example\.org$")]);
        Assert.False(policy.Allows(new EmailAddress("alice@Blocked1.EXAMPLE.org")));
        Assert.True(policy.Allows(new EmailAddress("blocked1.example.org@ok.example.org")));
    }

    [Fact]
    public void InvalidPatterns_FailAtConfigurationTime()
    {
        Assert.Throws<ArgumentException>(() => EmailDomainRule.Domain("*example.org"));
        Assert.ThrowsAny<ArgumentException>(() => EmailDomainRule.RegularExpression("["));
    }
}

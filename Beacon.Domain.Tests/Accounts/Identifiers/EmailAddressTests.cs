using Xunit;

using Beacon.Domain.Accounts.Identifiers;

namespace Beacon.Domain.Tests.Accounts.Identifiers;

public sealed class EmailAddressTests
{
    [Fact]
    public void Address_PreservesSpellingAndComparesWithoutCase()
    {
        var email = new EmailAddress("  A.B+Tag@Example.COM\t");
        Assert.Equal("A.B+Tag@Example.COM", email.Value);
        Assert.Equal("Example.COM", email.Domain);
        var addresses = new HashSet<EmailAddress> { email };
        Assert.Contains(new EmailAddress("a.b+tag@example.com"), addresses);
        Assert.DoesNotContain(new EmailAddress("ab+tag@example.com"), addresses);
        Assert.DoesNotContain(new EmailAddress("a.b@example.com"), addresses);
    }

    [Theory]
    [InlineData("")]
    [InlineData("alice")]
    [InlineData("alice@")]
    [InlineData("Alice <alice@example.org>")]
    [InlineData("alice@example.org,bob@example.org")]
    [InlineData("alice@exa\nmple.org")]
    public void Address_RejectsMalformedInput(string value)
    {
        Assert.Throws<ArgumentException>(() => new EmailAddress(value));
    }
}

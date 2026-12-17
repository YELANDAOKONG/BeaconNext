using Xunit;

using Beacon.Domain.Accounts.Identifiers;

namespace Beacon.Domain.Tests.Accounts.Identifiers;

public sealed class UserIdentifierTests
{
    [Theory]
    [InlineData("123")]
    [InlineData("_A_")]
    [InlineData("a__")]
    [InlineData("_Abc123456789012345_")]
    public void Constructor_WithValidUserIdentifier_PreservesOriginalSpelling(string value)
    {
        var userIdentifier = new UserIdentifier(value);

        Assert.Equal(value, userIdentifier.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("12")]
    [InlineData("___")]
    [InlineData("_Abc1234567890123456_")]
    [InlineData("@example")]
    [InlineData("ex-ample")]
    [InlineData(" example")]
    [InlineData("ex\u00E1mple")]
    [InlineData("user\u0661")]
    public void Constructor_WithInvalidUserIdentifier_ThrowsArgumentException(string value)
    {
        Assert.Throws<ArgumentException>("value", () => new UserIdentifier(value));
    }

    [Fact]
    public void Constructor_WithNullUserIdentifier_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("value", () => new UserIdentifier(null!));
    }

    [Fact]
    public void Equals_WithDifferentCasing_MatchesTheSameHashSetEntry()
    {
        var original = new UserIdentifier("_Example1");
        var lookup = new UserIdentifier("_example1");
        var userIdentifiers = new HashSet<UserIdentifier> { original };

        Assert.Equal(original, lookup);
        Assert.Contains(lookup, userIdentifiers);
    }

    [Fact]
    public void Equals_WithDifferentCharacters_ReturnsFalse()
    {
        var first = new UserIdentifier("example1");
        var second = new UserIdentifier("example2");

        Assert.NotEqual(first, second);
    }
}

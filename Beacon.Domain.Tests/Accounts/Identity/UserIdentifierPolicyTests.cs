using Xunit;

using Beacon.Domain.Accounts.Identifiers;
using Beacon.Domain.Accounts.Identity;

namespace Beacon.Domain.Tests.Accounts.Identity;

public sealed class UserIdentifierPolicyTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly UserIdentifier Current = new("Alice");
    private readonly UserIdentifierPolicy _policy = new();

    [Theory]
    [InlineData("Alice", UserIdentifierChange.Unchanged)]
    [InlineData("ALICE", UserIdentifierChange.CasingOnly)]
    [InlineData("Alice2", UserIdentifierChange.Replacement)]
    public void Classify_RequestedSpelling_DistinguishesCasingFromReplacement(
        string value, UserIdentifierChange expected)
    {
        Assert.Equal(expected, UserIdentifierPolicy.Classify(Current, new UserIdentifier(value)));
    }

    [Theory]
    [InlineData("Alice", UserIdentifierChange.Unchanged)]
    [InlineData("alice", UserIdentifierChange.LimitReached)]
    [InlineData("Bob", UserIdentifierChange.LimitReached)]
    public void Evaluate_ThreeRecentChanges_BlocksOnlyActualChanges(
        string value, UserIdentifierChange expected)
    {
        var actual = _policy.Evaluate(Current, new UserIdentifier(value),
            [Now.AddMinutes(-20), Now, Now.AddHours(-1).AddTicks(1)], Now);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Evaluate_ChangeExactlyOneHourOld_ReleasesQuota()
    {
        var actual = _policy.Evaluate(Current, new UserIdentifier("alice"),
            [Now.AddMinutes(-20), Now.AddHours(-1), Now.AddMinutes(-2)], Now);

        Assert.Equal(UserIdentifierChange.CasingOnly, actual);
    }

    [Fact]
    public void Evaluate_CustomLimit_UsesElapsedTimeAcrossOffsets()
    {
        var policy = new UserIdentifierPolicy(hourlyLimit: 1);
        var prior = Now.AddMinutes(-1).ToOffset(TimeSpan.FromHours(8));

        Assert.Equal(UserIdentifierChange.LimitReached, policy.Evaluate(Current, new UserIdentifier("Bob"), [prior], Now));
    }

    [Fact]
    public void Constructor_NegativeLimit_RejectsInvalidPolicy()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new UserIdentifierPolicy(-1));
    }
}

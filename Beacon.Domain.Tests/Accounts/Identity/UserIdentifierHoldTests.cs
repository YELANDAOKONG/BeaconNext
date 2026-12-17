using Xunit;

using Beacon.Domain.Accounts.Identifiers;
using Beacon.Domain.Accounts.Identity;

namespace Beacon.Domain.Tests.Accounts.Identity;

public sealed class UserIdentifierHoldTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly AccountIdentifier Owner = new(Guid.NewGuid());
    private static readonly UserIdentifier Current = new("Alice");
    private static readonly UserIdentifier Next = new("Bob");
    private readonly UserIdentifierPolicy _policy = new();

    [Theory]
    [InlineData("Alice")]
    [InlineData("ALICE")]
    public void CreateHold_SameIdentifier_DoesNotHoldCurrentId(string spelling)
    {
        Assert.Null(_policy.CreateHold(Owner, Current, new UserIdentifier(spelling), Now));
    }

    [Fact]
    public void CreateHold_Replacement_IsPrivateForSevenDaysByDefault()
    {
        var hold = _policy.CreateHold(Owner, Current, Next, Now);

        Assert.NotNull(hold);
        Assert.Equal("Alice", hold.Identifier.Value);
        Assert.Equal(Owner, hold.PreviousHolder);
        Assert.Equal(Now.AddDays(7), hold.ExpiresAt);
        Assert.Null(hold.ResolveRedirect(Now));
    }

    [Fact]
    public void CreateHold_ZeroDisablesHoldsAndNegativeDurationIsInvalid()
    {
        var policy = new UserIdentifierPolicy(holdDuration: TimeSpan.Zero);
        Assert.Null(policy.CreateHold(Owner, Current, Next, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UserIdentifierPolicy(holdDuration: TimeSpan.FromTicks(-1)));
    }

    [Fact]
    public void RedirectAndExclusiveClaim_EndAtConfiguredDeadline()
    {
        var policy = new UserIdentifierPolicy(holdDuration: TimeSpan.FromHours(2));
        var hold = policy.CreateHold(Owner, Current, Next, Now);
        Assert.NotNull(hold);
        var publicHold = hold with { RedirectEnabled = true };
        var deadline = Now.AddHours(2).ToOffset(TimeSpan.FromHours(8));
        var before = deadline.AddTicks(-1);
        var other = new AccountIdentifier(Guid.NewGuid());
        var requested = new UserIdentifier("ALICE");

        Assert.Equal(Owner, publicHold.ResolveRedirect(before));
        Assert.Null(publicHold.ResolveRedirect(deadline));
        Assert.True(UserIdentifierPolicy.CanClaim(requested, Owner, false, false, hold, before));
        Assert.False(UserIdentifierPolicy.CanClaim(requested, other, false, false, hold, before));
        Assert.False(UserIdentifierPolicy.CanClaim(requested, null, false, false, hold, before));
        Assert.True(UserIdentifierPolicy.CanClaim(requested, other, false, false, hold, deadline));
        Assert.True(UserIdentifierPolicy.CanClaim(requested, null, false, false, hold, deadline));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CanClaim_OccupiedOrReserved_BlocksEvenPreviousHolder(bool occupied, bool reserved)
    {
        var hold = _policy.CreateHold(Owner, Current, Next, Now);
        Assert.False(UserIdentifierPolicy.CanClaim(Current, Owner, occupied, reserved, hold, Now));
    }

    [Fact]
    public void CanClaim_Registration_RespectsBuiltInReservationIgnoringCase()
    {
        Assert.False(UserIdentifierPolicy.CanClaim(new UserIdentifier("AdMiN"), null, false, false, null, Now));
        Assert.True(UserIdentifierPolicy.CanClaim(Current, null, false, false, null, Now));
    }

    [Fact]
    public void CanClaim_UnrelatedHold_RejectsInconsistentInput()
    {
        var hold = _policy.CreateHold(Owner, Current, Next, Now);
        Assert.Throws<ArgumentException>(() => UserIdentifierPolicy.CanClaim(Next, Owner, false, false, hold, Now));
    }
}

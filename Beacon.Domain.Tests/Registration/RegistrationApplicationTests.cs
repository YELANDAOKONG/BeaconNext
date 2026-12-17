using Xunit;

using Beacon.Domain.Accounts.Identifiers;
using Beacon.Domain.Registration;

namespace Beacon.Domain.Tests.Registration;

public sealed class RegistrationApplicationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly AccountIdentifier Account = new(Guid.NewGuid());

    private static RegistrationApplication Submit(DateTimeOffset? deadline = null) =>
        new(Guid.NewGuid(), new UserIdentifier("Alice"), new EmailAddress("alice@example.org"), Now, deadline);

    [Fact]
    public void Pending_DefaultHasNoDeadlineAndApprovalRequiresDistinctId()
    {
        var application = Submit();
        var later = Now.AddYears(1);
        Assert.False(application.Expire(later));
        Assert.True(application.ReservesIdentifiers(later));
        Assert.Throws<ArgumentException>(() => application.Approve(new AccountIdentifier(application.Id), later));
        Assert.True(application.Approve(Account, later));
        Assert.Equal(Account, application.ApprovedAccount);
        Assert.Equal(RegistrationStatus.Approved, application.Status);
        AssertFinal(application, later);
    }

    [Fact]
    public void Deadline_ReleasesIdentifiersBeforeExpiryJobAndPreventsLateReview()
    {
        var deadline = Now.AddDays(1);
        var application = Submit(deadline);
        Assert.True(application.ReservesIdentifiers(deadline.AddTicks(-1)));
        Assert.False(application.Expire(deadline.AddTicks(-1)));
        Assert.False(application.ReservesIdentifiers(deadline));
        Assert.False(application.Approve(Account, deadline));
        Assert.False(application.Reject(deadline));
        Assert.False(application.Withdraw(deadline));
        Assert.False(application.Close(deadline));
        Assert.True(application.Expire(deadline.AddHours(1)));
        Assert.Equal(RegistrationStatus.Expired, application.Status);
        AssertFinal(application, deadline);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rejection_KeepsReservationUntilApprovalOrClosure(bool approve)
    {
        var application = Submit(Now.AddHours(1));
        Assert.True(application.Reject(Now, "Incomplete", "Review note"));
        Assert.Equal("Incomplete", application.RejectionReason);
        Assert.Equal("Review note", application.AdministrativeNote);
        var later = Now.AddDays(1);
        Assert.True(application.ReservesIdentifiers(later));
        Assert.False(application.Expire(later));
        Assert.False(application.Withdraw(later));
        Assert.False(application.Reject(later));
        Assert.True(approve ? application.Approve(Account, later) : application.Close(later));
        Assert.Equal(approve ? RegistrationStatus.Approved : RegistrationStatus.Closed, application.Status);
        AssertFinal(application, later);
    }

    [Fact]
    public void ReturnToReview_UsesNewDeadlineAndClearsPreviousDecision()
    {
        var application = Submit();
        Assert.False(application.ReturnToReview(Now));
        Assert.True(application.Reject(Now, "Incomplete", "Review note"));
        Assert.Throws<ArgumentOutOfRangeException>(() => application.ReturnToReview(Now, Now));
        Assert.Equal(RegistrationStatus.Rejected, application.Status);
        Assert.True(application.ReturnToReview(Now, Now.AddHours(1)));
        Assert.Null(application.RejectionReason);
        Assert.Null(application.AdministrativeNote);
        Assert.True(application.Expire(Now.AddHours(1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pending_ClosureAndWithdrawalReleaseIdentifiers(bool withdraw)
    {
        var application = Submit();
        Assert.True(withdraw ? application.Withdraw(Now) : application.Close(Now));
        Assert.Equal(withdraw ? RegistrationStatus.Withdrawn : RegistrationStatus.Closed, application.Status);
        AssertFinal(application, Now);
    }

    [Fact]
    public void Retention_OnlyStartsOnFinalDecision()
    {
        var application = Submit();
        Assert.Null(application.CleanupDeadline());
        Assert.True(application.Reject(Now));
        Assert.Null(application.CleanupDeadline());
        var approvedAt = Now.AddDays(2);
        Assert.True(application.Approve(Account, approvedAt));
        Assert.Equal(approvedAt.AddDays(90), application.CleanupDeadline());
        Assert.Equal(approvedAt.AddDays(5), application.CleanupDeadline(TimeSpan.FromDays(5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => application.CleanupDeadline(TimeSpan.FromDays(-1)));
    }

    private static void AssertFinal(RegistrationApplication application, DateTimeOffset finalizedAt)
    {
        Assert.Equal(finalizedAt, application.FinalizedAt);
        var days = application.Status == RegistrationStatus.Approved ? 90 : 30;
        Assert.Equal(finalizedAt.AddDays(days), application.CleanupDeadline());
        Assert.False(application.ReservesIdentifiers(finalizedAt));
        Assert.False(application.ReturnToReview(finalizedAt));
        Assert.False(application.Approve(Account, finalizedAt));
        Assert.False(application.Close(finalizedAt));
        Assert.False(application.Reject(finalizedAt));
        Assert.False(application.Withdraw(finalizedAt));
        Assert.False(application.Expire(finalizedAt));
    }
}

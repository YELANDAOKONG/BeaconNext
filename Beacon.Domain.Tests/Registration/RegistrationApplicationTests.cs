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

    [Fact]
    public void BeforeSubmission_NoReservationOrReviewIsPossible()
    {
        var before = Now.AddTicks(-1);
        var application = Submit();
        Assert.False(application.ReservesIdentifiers(before));
        Assert.False(application.Approve(Account, before));
        Assert.False(application.Close(before));
        Assert.False(application.Reject(before));
        Assert.False(application.Withdraw(before));
        Assert.Null(application.FinalizedAt);
        Assert.True(application.Reject(Now));
        Assert.False(application.ReturnToReview(before));
        Assert.False(application.Approve(Account, before));
        Assert.False(application.Close(before));
        Assert.Equal(RegistrationStatus.Rejected, application.Status);
    }

    [Fact]
    public void Restore_Approved_PreservesDecisionAndCleanupDeadline()
    {
        var source = Submit();
        var approvedAt = Now.AddDays(3);
        var restored = RegistrationApplication.Restore(source.Id, source.UserId, source.Email, Now,
            RegistrationStatus.Approved, approvedAt, approvedAccount: Account,
            rejectionReason: "Incomplete", administrativeNote: "Reviewed again");
        Assert.Equal(Account, restored.ApprovedAccount);
        Assert.Equal("Incomplete", restored.RejectionReason);
        Assert.Equal("Reviewed again", restored.AdministrativeNote);
        AssertFinal(restored, approvedAt);
    }

    [Fact]
    public void Restore_ReviewCannotMoveBackInTime()
    {
        var source = Submit();
        var rejected = Now.AddHours(1);
        var restored = RegistrationApplication.Restore(source.Id, source.UserId, source.Email, Now,
            RegistrationStatus.Rejected, rejected);
        Assert.False(restored.ReturnToReview(Now));
        Assert.False(restored.Approve(Account, Now));
        Assert.False(restored.Close(Now));
        var reopened = rejected.AddHours(1);
        Assert.True(restored.ReturnToReview(reopened));
        Assert.False(restored.Withdraw(rejected));
        Assert.False(restored.Reject(rejected));
        Assert.True(restored.Approve(Account, reopened));
        AssertFinal(restored, reopened);
    }

    [Fact]
    public void Restore_RejectsImpossibleRegistrationSnapshots()
    {
        var source = Submit();
        RegistrationApplication Restore(RegistrationStatus status, DateTimeOffset since,
            AccountIdentifier? account = null, DateTimeOffset? deadline = null) =>
            RegistrationApplication.Restore(source.Id, source.UserId, source.Email, Now,
                status, since, reviewDeadline: deadline, approvedAccount: account);

        Assert.Throws<ArgumentOutOfRangeException>(() => Restore(RegistrationStatus.Closed, Now.AddTicks(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Restore(RegistrationStatus.Pending, Now, deadline: Now));
        Assert.Throws<ArgumentException>(() => Restore(RegistrationStatus.Approved, Now));
        Assert.Throws<ArgumentException>(() => Restore(RegistrationStatus.Approved, Now, new AccountIdentifier(source.Id)));
        Assert.Throws<ArgumentException>(() => Restore(RegistrationStatus.Pending, Now, Account));
        Assert.Throws<ArgumentException>(() => Restore(RegistrationStatus.Closed, Now, deadline: Now.AddHours(1)));
        Assert.Throws<ArgumentException>(() => Restore((RegistrationStatus)999, Now));
    }
}

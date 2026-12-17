using Xunit;

using Beacon.Domain.Accounts.Lifecycle;

namespace Beacon.Domain.Tests.Accounts.Lifecycle;

public sealed class AccountLifecycleTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);

    private readonly AccountLifecycle _account = new();
    private readonly Guid _requestId = Guid.NewGuid();

    [Fact]
    public void RequestDeletion_InvalidRequest_LeavesAccountActive()
    {
        Assert.Throws<ArgumentException>(() => _account.RequestDeletion(Guid.Empty, Start, Week));
        Assert.Throws<ArgumentOutOfRangeException>(() => _account.RequestDeletion(_requestId, Start, TimeSpan.Zero));
        Assert.Equal(AccountState.Active, _account.State);
        Assert.Null(_account.PendingDeletion);
    }

    [Fact]
    public void CompleteDeletion_StaleRequest_CannotAffectReplacement()
    {
        _account.RequestDeletion(_requestId, Start, Week);
        _account.CancelDeletion(_requestId, Start.AddDays(1));
        var next = Guid.NewGuid();
        _account.RequestDeletion(next, Start.AddDays(2), Week);

        Assert.Throws<InvalidOperationException>(() => _account.CancelDeletion(_requestId, Start.AddDays(3)));
        Assert.Throws<InvalidOperationException>(() => _account.CompleteDeletion(_requestId, Start.AddDays(9)));
        Assert.Equal(next, _account.PendingDeletion?.Id);
    }

    [Fact]
    public void CompleteDeletion_AtDeadline_BlocksAccessAndCompetingTransitions()
    {
        _account.RequestDeletion(_requestId, Start, Week);
        var end = Start + Week;
        Assert.Throws<InvalidOperationException>(() => _account.CompleteDeletion(_requestId, end.AddTicks(-1)));
        Assert.False(_account.Allows(AccountOperation.SignIn, end));
        Assert.Throws<InvalidOperationException>(() => _account.CancelDeletion(_requestId, end));
        Assert.Throws<InvalidOperationException>(() => _account.Ban(end));
        Assert.Throws<InvalidOperationException>(() => _account.PauseDeletion(_requestId, end));

        _account.CompleteDeletion(_requestId, end);
        Assert.Equal(AccountState.Deleted, _account.State);
        Assert.Null(_account.PendingDeletion);
        Assert.Throws<InvalidOperationException>(() => _account.Memorialize(true));
        Assert.Throws<InvalidOperationException>(() => _account.Suspend(end));
    }

    [Fact]
    public void ResumeDeletion_MaintenanceSpansOriginalDeadline_PreservesRemainingTime()
    {
        _account.RequestDeletion(_requestId, Start, Week);
        _account.PauseDeletion(_requestId, Start.AddDays(6));
        Assert.False(_account.Allows(AccountOperation.CancelDeletion, Start.AddDays(6)));
        Assert.Throws<InvalidOperationException>(() => _account.CompleteDeletion(_requestId, Start.AddDays(10)));
        Assert.Throws<InvalidOperationException>(() => _account.ResumeDeletion(_requestId, Start.AddDays(5)));
        _account.ResumeDeletion(_requestId, Start.AddDays(10));

        Assert.Equal(Start.AddDays(11), _account.PendingDeletion?.Deadline);
        _account.CompleteDeletion(_requestId, Start.AddDays(11));
        Assert.Equal(AccountState.Deleted, _account.State);
    }

    [Fact]
    public void Ban_SuspendedAccount_DoesNotRestoreSuspensionOrDeletionAfterExpiry()
    {
        _account.RequestDeletion(_requestId, Start, Week);
        _account.Suspend(Start);
        Assert.Null(_account.PendingDeletion);
        _account.Ban(Start, Start.AddHours(1));
        Assert.False(_account.ExpireSanction(Start));
        Assert.True(_account.Allows(AccountOperation.SignIn, Start.AddHours(1)));
        Assert.True(_account.ExpireSanction(Start.AddHours(1)));
        Assert.Equal(AccountState.Active, _account.State);
        Assert.Null(_account.SanctionEndsAt);
        Assert.False(_account.ExpireSanction(Start.AddHours(2)));
    }

    [Fact]
    public void Ban_DuringCoolingOff_CancelsRequestOnlyAfterValidation()
    {
        _account.RequestDeletion(_requestId, Start, Week);
        Assert.Throws<ArgumentOutOfRangeException>(() => _account.Ban(Start, Start));
        Assert.NotNull(_account.PendingDeletion);
        _account.Ban(Start);
        Assert.Null(_account.PendingDeletion);
        Assert.False(_account.ExpireSanction(Start.AddYears(1)));
        Assert.Throws<InvalidOperationException>(() => _account.Memorialize(true));
        _account.LiftSanction();
        Assert.Equal(AccountState.Active, _account.State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Memorialize_ActiveAccount_PreservesChoiceUntilRevocation(bool allowInteractions)
    {
        _account.Memorialize(allowInteractions);
        Assert.Equal(allowInteractions, _account.MemorialInteractionsAllowed);
        Assert.Throws<InvalidOperationException>(() => _account.RequestDeletion(_requestId, Start, Week));
        _account.RevokeMemorialStatus();
        Assert.Null(_account.MemorialInteractionsAllowed);
        Assert.Equal(AccountState.Active, _account.State);
    }

    [Fact]
    public void Allows_StateChanges_EnforcesAccountRestrictions()
    {
        Assert.True(_account.Allows(AccountOperation.Administer, Start));
        Assert.False(_account.Allows((AccountOperation)999, Start));
        _account.RequestDeletion(_requestId, Start, Week);
        Assert.Throws<InvalidOperationException>(() => _account.Memorialize(false));
        Assert.True(_account.Allows(AccountOperation.CancelDeletion, Start));
        Assert.False(_account.Allows(AccountOperation.Administer, Start));
        _account.Suspend(Start);
        Assert.False(_account.Allows(AccountOperation.ChangeUserId, Start));
        Assert.False(_account.Allows(AccountOperation.RequestDeletion, Start));
        Assert.True(_account.Allows(AccountOperation.RecoverAccount, Start));
        Assert.True(_account.Allows(AccountOperation.AccessArchive, Start));
        _account.Ban(Start);
        AssertNoAccess();
        _account.LiftSanction();
        _account.Memorialize(true);
        AssertNoAccess();
        _account.DeleteImmediately();
        Assert.Null(_account.MemorialInteractionsAllowed);
        AssertNoAccess();
    }

    private void AssertNoAccess()
    {
        foreach (var operation in Enum.GetValues<AccountOperation>())
        {
            Assert.False(_account.Allows(operation, Start));
        }
    }

    [Fact]
    public void BeforeRequest_MaintenanceCannotExtendCoolingOff()
    {
        _account.RequestDeletion(_requestId, Start, Week);
        var before = Start.AddHours(-1);
        Assert.Throws<InvalidOperationException>(() => _account.PauseDeletion(_requestId, before));
        Assert.False(_account.Allows(AccountOperation.CancelDeletion, before));
        Assert.Throws<InvalidOperationException>(() => _account.CancelDeletion(_requestId, before));
        _account.PauseDeletion(_requestId, Start);
        _account.ResumeDeletion(_requestId, Start.AddHours(1));
        Assert.Equal(Start.AddHours(1) + Week, _account.PendingDeletion?.Deadline);
    }

    [Fact]
    public void Restore_PausedRequest_PreservesRemainingTimeAcrossMaintenanceWindows()
    {
        var paused = Start.AddHours(1);
        var resumed = Start.AddHours(3);
        var request = new DeletionRequest(_requestId, Start, Start + Week, pausedAt: paused);
        var restored = AccountLifecycle.Restore(AccountState.CoolingOff, pendingDeletion: request);
        Assert.False(restored.Allows(AccountOperation.CancelDeletion, paused));
        Assert.Throws<InvalidOperationException>(() => restored.Ban(Start));
        restored.ResumeDeletion(_requestId, resumed);
        var running = Assert.IsType<DeletionRequest>(restored.PendingDeletion);
        Assert.Equal(Start, running.CreatedAt);
        Assert.Equal(resumed, running.LastResumedAt);
        Assert.Equal(Start.AddHours(2) + Week, running.Deadline);

        var reloaded = AccountLifecycle.Restore(AccountState.CoolingOff,
            new DeletionRequest(running.Id, running.CreatedAt, running.Deadline, running.PausedAt, running.LastResumedAt));
        Assert.Throws<InvalidOperationException>(() => reloaded.PauseDeletion(_requestId, resumed.AddTicks(-1)));
        reloaded.PauseDeletion(_requestId, resumed);
        reloaded.ResumeDeletion(_requestId, resumed.AddHours(1));
        reloaded.CompleteDeletion(_requestId, Start.AddHours(3) + Week);
        Assert.Equal(AccountState.Deleted, reloaded.State);
    }

    [Fact]
    public void Restore_PreservesSanctionAndMemorialSettingsWithoutApplyingTransitions()
    {
        var banned = AccountLifecycle.Restore(AccountState.Banned, sanctionEndsAt: Start);
        Assert.Equal(AccountState.Banned, banned.State);
        Assert.True(banned.ExpireSanction(Start));
        var memorial = AccountLifecycle.Restore(AccountState.Memorialized, memorialInteractionsAllowed: false);
        Assert.False(memorial.MemorialInteractionsAllowed);
        memorial.RevokeMemorialStatus();
        Assert.Equal(AccountState.Active, memorial.State);
    }

    [Fact]
    public void Restore_RejectsInconsistentLifecycleFields()
    {
        Assert.Throws<ArgumentException>(() => AccountLifecycle.Restore(AccountState.CoolingOff));
        Assert.Throws<ArgumentException>(() => AccountLifecycle.Restore(AccountState.Active, sanctionEndsAt: Start));
        Assert.Throws<ArgumentException>(() => AccountLifecycle.Restore(AccountState.Memorialized));
        Assert.Throws<ArgumentException>(() => AccountLifecycle.Restore((AccountState)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeletionRequest(_requestId, Start, Start));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DeletionRequest(_requestId, Start, Start + Week, pausedAt: Start.AddTicks(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DeletionRequest(_requestId, Start, Start + Week, pausedAt: Start + Week));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DeletionRequest(_requestId, Start, Start + Week, pausedAt: Start, lastResumedAt: Start.AddHours(1)));
    }
}

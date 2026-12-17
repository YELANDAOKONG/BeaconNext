namespace Beacon.Domain.Accounts.Lifecycle;

public sealed class AccountLifecycle
{
    public AccountState State { get; private set; } = AccountState.Active;
    public DeletionRequest? PendingDeletion { get; private set; }
    public DateTimeOffset? SanctionEndsAt { get; private set; }
    public bool? MemorialInteractionsAllowed { get; private set; }

    public static AccountLifecycle Restore(AccountState state, DeletionRequest? pendingDeletion = null,
        DateTimeOffset? sanctionEndsAt = null, bool? memorialInteractionsAllowed = null)
    {
        var valid = state switch
        {
            AccountState.Active or AccountState.Deleted =>
                pendingDeletion is null && sanctionEndsAt is null && memorialInteractionsAllowed is null,
            AccountState.CoolingOff =>
                pendingDeletion is not null && sanctionEndsAt is null && memorialInteractionsAllowed is null,
            AccountState.Suspended or AccountState.Banned =>
                pendingDeletion is null && memorialInteractionsAllowed is null,
            AccountState.Memorialized =>
                pendingDeletion is null && sanctionEndsAt is null && memorialInteractionsAllowed.HasValue,
            _ => false
        };
        if (!valid)
        {
            throw new ArgumentException("The lifecycle fields do not match the account state.", nameof(state));
        }

        return new AccountLifecycle
        {
            State = state,
            PendingDeletion = pendingDeletion,
            SanctionEndsAt = sanctionEndsAt,
            MemorialInteractionsAllowed = memorialInteractionsAllowed
        };
    }

    // State eligibility is only the first check. It never grants a role or bypasses authentication.
    public bool Allows(AccountOperation operation, DateTimeOffset now)
    {
        if (PendingDeletion?.IsDue(now) == true)
        {
            return false;
        }

        var state = SanctionEndsAt <= now ? AccountState.Active : State;
        return operation switch
        {
            AccountOperation.SignIn or AccountOperation.ReadCommunity or
            AccountOperation.ChangeEmail or AccountOperation.ChangePassword or
            AccountOperation.ManageCredentials or AccountOperation.ResetPassword or
            AccountOperation.RecoverAccount or AccountOperation.ManageSessions or
            AccountOperation.ViewPersonalAudit or AccountOperation.AccessArchive =>
                state is AccountState.Active or AccountState.Suspended or AccountState.CoolingOff,
            AccountOperation.ChangeUserId or AccountOperation.WriteCommunity or
            AccountOperation.RequestDeletion or AccountOperation.Administer =>
                state == AccountState.Active,
            AccountOperation.CancelDeletion => PendingDeletion?.IsRunning(now) == true,
            _ => false
        };
    }

    public void RequestDeletion(Guid requestId, DateTimeOffset now, TimeSpan coolingOff)
    {
        RequireState(AccountState.Active);
        if (coolingOff <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(coolingOff));
        }

        PendingDeletion = new DeletionRequest(requestId, now, now + coolingOff);
        State = AccountState.CoolingOff;
    }

    public void PauseDeletion(Guid requestId, DateTimeOffset now)
    {
        PendingDeletion = RequireRequest(requestId).Pause(now);
    }

    public void ResumeDeletion(Guid requestId, DateTimeOffset now)
    {
        PendingDeletion = RequireRequest(requestId).Resume(now);
    }

    public void CancelDeletion(Guid requestId, DateTimeOffset now)
    {
        var request = RequireRequest(requestId);
        if (!request.IsRunning(now))
        {
            throw new InvalidOperationException("Cancellation requires a running cooling-off period.");
        }

        TransitionTo(AccountState.Active);
    }

    public void CompleteDeletion(Guid requestId, DateTimeOffset now)
    {
        if (!RequireRequest(requestId).IsDue(now))
        {
            throw new InvalidOperationException("The cooling-off period has not ended.");
        }

        TransitionTo(AccountState.Deleted);
    }

    public void DeleteImmediately()
    {
        if (State == AccountState.Deleted)
        {
            throw new InvalidOperationException("The account is already deleted.");
        }

        TransitionTo(AccountState.Deleted);
    }

    public void Suspend(DateTimeOffset now, DateTimeOffset? endsAt = null)
    {
        ApplySanction(AccountState.Suspended, now, endsAt);
    }

    public void Ban(DateTimeOffset now, DateTimeOffset? endsAt = null)
    {
        ApplySanction(AccountState.Banned, now, endsAt);
    }

    public void LiftSanction()
    {
        if (State is not (AccountState.Banned or AccountState.Suspended))
        {
            throw new InvalidOperationException("The account has no sanction.");
        }

        TransitionTo(AccountState.Active);
    }

    public bool ExpireSanction(DateTimeOffset now)
    {
        if (SanctionEndsAt is not { } end || now < end)
        {
            return false;
        }

        LiftSanction();
        return true;
    }

    public void Memorialize(bool allowInteractions)
    {
        RequireState(AccountState.Active);
        State = AccountState.Memorialized;
        MemorialInteractionsAllowed = allowInteractions;
    }

    public void RevokeMemorialStatus()
    {
        RequireState(AccountState.Memorialized);
        TransitionTo(AccountState.Active);
    }

    private void ApplySanction(AccountState sanction, DateTimeOffset now, DateTimeOffset? endsAt)
    {
        if (endsAt <= now)
        {
            throw new ArgumentOutOfRangeException(nameof(endsAt));
        }

        var replacesSuspension = State == AccountState.Suspended && sanction == AccountState.Banned;
        if (State is not (AccountState.Active or AccountState.CoolingOff) && !replacesSuspension)
        {
            throw new InvalidOperationException("The account cannot enter this sanction state.");
        }

        if (PendingDeletion is { } request && now < (request.PausedAt ?? request.LastResumedAt ?? request.CreatedAt))
        {
            throw new InvalidOperationException("A sanction cannot precede the current deletion state.");
        }

        if (PendingDeletion?.IsDue(now) == true)
        {
            throw new InvalidOperationException("The deletion deadline has passed.");
        }

        TransitionTo(sanction);
        SanctionEndsAt = endsAt;
    }

    private DeletionRequest RequireRequest(Guid requestId)
    {
        if (PendingDeletion is not { } request || request.Id != requestId)
        {
            throw new InvalidOperationException("The pending deletion request does not match.");
        }

        return request;
    }

    private void RequireState(AccountState expected)
    {
        if (State != expected)
        {
            throw new InvalidOperationException("The account state does not allow this operation.");
        }
    }

    private void TransitionTo(AccountState state)
    {
        PendingDeletion = null;
        SanctionEndsAt = null;
        MemorialInteractionsAllowed = null;
        State = state;
    }
}

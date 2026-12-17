using Beacon.Domain.Accounts.Identifiers;

namespace Beacon.Domain.Registration;

public sealed class RegistrationApplication
{
    private static readonly TimeSpan ApprovedRetention = TimeSpan.FromDays(90);
    private static readonly TimeSpan OtherFinalRetention = TimeSpan.FromDays(30);

    public RegistrationApplication(Guid id, UserIdentifier userId, EmailAddress email,
        DateTimeOffset submittedAt, DateTimeOffset? reviewDeadline = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A registration application requires a nonempty ID.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(userId);
        ArgumentNullException.ThrowIfNull(email);
        ValidateDeadline(submittedAt, reviewDeadline);
        Id = id;
        UserId = userId;
        Email = email;
        SubmittedAt = submittedAt;
        StatusSince = submittedAt;
        ReviewDeadline = reviewDeadline;
    }

    public Guid Id { get; }
    public UserIdentifier UserId { get; }
    public EmailAddress Email { get; }
    public DateTimeOffset SubmittedAt { get; }
    public DateTimeOffset? ReviewDeadline { get; private set; }
    public RegistrationStatus Status { get; private set; } = RegistrationStatus.Pending;
    public AccountIdentifier? ApprovedAccount { get; private set; }
    public DateTimeOffset StatusSince { get; private set; }
    public DateTimeOffset? FinalizedAt =>
        Status is RegistrationStatus.Pending or RegistrationStatus.Rejected ? null : StatusSince;
    public string? RejectionReason { get; private set; }
    public string? AdministrativeNote { get; private set; }

    public static RegistrationApplication Restore(
        Guid id, UserIdentifier userId, EmailAddress email, DateTimeOffset submittedAt,
        RegistrationStatus status, DateTimeOffset statusSince, DateTimeOffset? reviewDeadline = null,
        AccountIdentifier? approvedAccount = null, string? rejectionReason = null, string? administrativeNote = null)
    {
        if (statusSince < submittedAt || (status == RegistrationStatus.Expired && statusSince == submittedAt))
        {
            throw new ArgumentOutOfRangeException(nameof(statusSince));
        }

        ValidateDeadline(statusSince, reviewDeadline);
        var hasNotes = rejectionReason is not null || administrativeNote is not null;
        var valid = status switch
        {
            RegistrationStatus.Pending => approvedAccount is null && !hasNotes,
            RegistrationStatus.Rejected => approvedAccount is null && reviewDeadline is null,
            RegistrationStatus.Approved => approvedAccount is not null && approvedAccount.Value != id
                && reviewDeadline is null,
            RegistrationStatus.Closed => approvedAccount is null && reviewDeadline is null,
            RegistrationStatus.Withdrawn or RegistrationStatus.Expired =>
                approvedAccount is null && reviewDeadline is null && !hasNotes,
            _ => false
        };
        if (!valid)
        {
            throw new ArgumentException("The registration fields do not match the status.", nameof(status));
        }

        return new RegistrationApplication(id, userId, email, submittedAt, reviewDeadline)
        {
            Status = status,
            StatusSince = statusSince,
            ApprovedAccount = approvedAccount,
            RejectionReason = rejectionReason,
            AdministrativeNote = administrativeNote
        };
    }

    public bool ReservesIdentifiers(DateTimeOffset now) =>
        now >= SubmittedAt && (Status == RegistrationStatus.Rejected ||
            (Status == RegistrationStatus.Pending && !IsDue(now)));

    public DateTimeOffset? CleanupDeadline(TimeSpan? retention = null)
    {
        if (retention < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(retention));
        }

        var duration = retention ?? (Status == RegistrationStatus.Approved ? ApprovedRetention : OtherFinalRetention);
        return FinalizedAt + duration;
    }

    public bool Expire(DateTimeOffset now)
    {
        if (!IsDue(now))
        {
            return false;
        }

        Finish(RegistrationStatus.Expired, ReviewDeadline!.Value);
        return true;
    }

    public bool Approve(AccountIdentifier account, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (account.Value == Id)
        {
            throw new ArgumentException("The account requires a separate ID.", nameof(account));
        }

        if (now < StatusSince || !ReservesIdentifiers(now))
        {
            return false;
        }

        ApprovedAccount = account;
        Finish(RegistrationStatus.Approved, now);
        return true;
    }

    public bool Reject(DateTimeOffset now, string? reason = null, string? administrativeNote = null)
    {
        if (Status != RegistrationStatus.Pending || now < StatusSince || IsDue(now))
        {
            return false;
        }

        StatusSince = now;
        Status = RegistrationStatus.Rejected;
        ReviewDeadline = null;
        RejectionReason = reason;
        AdministrativeNote = administrativeNote;
        return true;
    }

    public bool ReturnToReview(DateTimeOffset now, DateTimeOffset? reviewDeadline = null)
    {
        if (Status != RegistrationStatus.Rejected || now < StatusSince)
        {
            return false;
        }

        ValidateDeadline(now, reviewDeadline);
        StatusSince = now;
        Status = RegistrationStatus.Pending;
        ReviewDeadline = reviewDeadline;
        RejectionReason = null;
        AdministrativeNote = null;
        return true;
    }

    public bool Withdraw(DateTimeOffset now)
    {
        if (Status != RegistrationStatus.Pending || now < StatusSince || IsDue(now))
        {
            return false;
        }

        Finish(RegistrationStatus.Withdrawn, now);
        return true;
    }

    public bool Close(DateTimeOffset now)
    {
        if (now < StatusSince || !ReservesIdentifiers(now))
        {
            return false;
        }

        Finish(RegistrationStatus.Closed, now);
        return true;
    }

    private bool IsDue(DateTimeOffset now) =>
        Status == RegistrationStatus.Pending && ReviewDeadline <= now;

    private void Finish(RegistrationStatus status, DateTimeOffset now)
    {
        Status = status;
        StatusSince = now;
        ReviewDeadline = null;
    }

    private static void ValidateDeadline(DateTimeOffset now, DateTimeOffset? deadline)
    {
        if (deadline <= now)
        {
            throw new ArgumentOutOfRangeException(nameof(deadline));
        }
    }
}

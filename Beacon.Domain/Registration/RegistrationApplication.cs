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
        ReviewDeadline = reviewDeadline;
    }

    public Guid Id { get; }
    public UserIdentifier UserId { get; }
    public EmailAddress Email { get; }
    public DateTimeOffset SubmittedAt { get; }
    public DateTimeOffset? ReviewDeadline { get; private set; }
    public RegistrationStatus Status { get; private set; } = RegistrationStatus.Pending;
    public AccountIdentifier? ApprovedAccount { get; private set; }
    public DateTimeOffset? FinalizedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public string? AdministrativeNote { get; private set; }

    public bool ReservesIdentifiers(DateTimeOffset now) =>
        Status == RegistrationStatus.Rejected ||
        (Status == RegistrationStatus.Pending && !IsDue(now));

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

        if (!ReservesIdentifiers(now))
        {
            return false;
        }

        ApprovedAccount = account;
        Finish(RegistrationStatus.Approved, now);
        return true;
    }

    public bool Reject(DateTimeOffset now, string? reason = null, string? administrativeNote = null)
    {
        if (Status != RegistrationStatus.Pending || IsDue(now))
        {
            return false;
        }

        Status = RegistrationStatus.Rejected;
        ReviewDeadline = null;
        RejectionReason = reason;
        AdministrativeNote = administrativeNote;
        return true;
    }

    public bool ReturnToReview(DateTimeOffset now, DateTimeOffset? reviewDeadline = null)
    {
        if (Status != RegistrationStatus.Rejected)
        {
            return false;
        }

        ValidateDeadline(now, reviewDeadline);
        Status = RegistrationStatus.Pending;
        ReviewDeadline = reviewDeadline;
        RejectionReason = null;
        AdministrativeNote = null;
        return true;
    }

    public bool Withdraw(DateTimeOffset now)
    {
        if (Status != RegistrationStatus.Pending || IsDue(now))
        {
            return false;
        }

        Finish(RegistrationStatus.Withdrawn, now);
        return true;
    }

    public bool Close(DateTimeOffset now)
    {
        if (!ReservesIdentifiers(now))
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
        FinalizedAt = now;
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

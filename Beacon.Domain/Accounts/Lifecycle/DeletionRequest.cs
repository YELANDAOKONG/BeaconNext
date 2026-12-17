namespace Beacon.Domain.Accounts.Lifecycle;

public sealed record DeletionRequest
{
    public DeletionRequest(Guid id, DateTimeOffset createdAt, DateTimeOffset deadline,
        DateTimeOffset? pausedAt = null, DateTimeOffset? lastResumedAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A deletion request requires a nonempty ID.", nameof(id));
        }

        if (deadline <= createdAt)
        {
            throw new ArgumentOutOfRangeException(nameof(deadline));
        }

        if (lastResumedAt < createdAt || lastResumedAt >= deadline)
        {
            throw new ArgumentOutOfRangeException(nameof(lastResumedAt));
        }

        if (pausedAt < (lastResumedAt ?? createdAt) || pausedAt >= deadline)
        {
            throw new ArgumentOutOfRangeException(nameof(pausedAt));
        }

        Id = id;
        CreatedAt = createdAt;
        LastResumedAt = lastResumedAt;
        PausedAt = pausedAt;
        Deadline = deadline;
    }

    public Guid Id { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset? LastResumedAt { get; private init; }
    public DateTimeOffset Deadline { get; private init; }
    public DateTimeOffset? PausedAt { get; private init; }

    public bool IsDue(DateTimeOffset now) => PausedAt is null && now >= Deadline;

    internal bool IsRunning(DateTimeOffset now) =>
        PausedAt is null && now >= (LastResumedAt ?? CreatedAt) && now < Deadline;

    internal DeletionRequest Pause(DateTimeOffset now)
    {
        if (!IsRunning(now))
        {
            throw new InvalidOperationException("Only an unexpired running request can be paused.");
        }

        return this with { PausedAt = now };
    }

    internal DeletionRequest Resume(DateTimeOffset now)
    {
        if (PausedAt is not { } start || now < start)
        {
            throw new InvalidOperationException("Resumption requires an earlier maintenance pause.");
        }

        return this with { Deadline = now + (Deadline - start), PausedAt = null, LastResumedAt = now };
    }
}

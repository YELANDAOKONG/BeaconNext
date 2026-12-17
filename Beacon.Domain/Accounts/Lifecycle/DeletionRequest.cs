namespace Beacon.Domain.Accounts.Lifecycle;

public sealed record DeletionRequest
{
    internal DeletionRequest(Guid id, DateTimeOffset deadline)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A deletion request requires a nonempty ID.", nameof(id));
        }

        Id = id;
        Deadline = deadline;
    }

    public Guid Id { get; }
    public DateTimeOffset Deadline { get; private init; }
    public DateTimeOffset? PausedAt { get; private init; }

    public bool IsDue(DateTimeOffset now) => PausedAt is null && now >= Deadline;

    internal DeletionRequest Pause(DateTimeOffset now)
    {
        if (PausedAt.HasValue || IsDue(now))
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

        return this with { Deadline = now + (Deadline - start), PausedAt = null };
    }
}

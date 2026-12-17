using Beacon.Domain.Accounts.Identifiers;

namespace Beacon.Domain.Accounts.Identity;

public sealed class UserIdentifierPolicy
{
    private const int DefaultHourlyLimit = 3;
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);
    private static readonly TimeSpan DefaultHoldDuration = TimeSpan.FromDays(7);
    private static readonly UserIdentifier Admin = new("admin");
    private readonly TimeSpan _holdDuration;
    private readonly int _hourlyLimit;

    public UserIdentifierPolicy(int hourlyLimit = DefaultHourlyLimit, TimeSpan? holdDuration = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hourlyLimit);
        _hourlyLimit = hourlyLimit;
        _holdDuration = holdDuration ?? DefaultHoldDuration;
        ArgumentOutOfRangeException.ThrowIfLessThan(_holdDuration, TimeSpan.Zero, nameof(holdDuration));
    }

    public UserIdentifierChange Evaluate(
        UserIdentifier current,
        UserIdentifier requested,
        IEnumerable<DateTimeOffset> ownerChanges,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(ownerChanges);
        var change = Classify(current, requested);
        if (change == UserIdentifierChange.Unchanged)
        {
            return change;
        }

        var count = ownerChanges
            .Where(time => time <= now && now - time < Window)
            .Take(_hourlyLimit)
            .Count();

        return count == _hourlyLimit ? UserIdentifierChange.LimitReached : change;
    }

    public static UserIdentifierChange Classify(UserIdentifier current, UserIdentifier requested)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(requested);

        if (current.Value == requested.Value)
        {
            return UserIdentifierChange.Unchanged;
        }

        return current == requested ? UserIdentifierChange.CasingOnly : UserIdentifierChange.Replacement;
    }

    public UserIdentifierHold? CreateHold(
        AccountIdentifier owner,
        UserIdentifier current,
        UserIdentifier replacement,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (Classify(current, replacement) != UserIdentifierChange.Replacement || _holdDuration == TimeSpan.Zero)
        {
            return null;
        }

        return new UserIdentifierHold(current, owner, now + _holdDuration);
    }

    public static bool CanClaim(
        UserIdentifier requested,
        AccountIdentifier? claimant,
        bool isOccupied,
        bool isReserved,
        UserIdentifierHold? hold,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(requested);
        if (hold is not null && hold.Identifier != requested)
        {
            throw new ArgumentException("The hold must match the requested user ID.", nameof(hold));
        }

        if (requested == Admin || isOccupied || isReserved)
        {
            return false;
        }

        return hold is null || now >= hold.ExpiresAt || claimant == hold.PreviousHolder;
    }
}

using Beacon.Domain.Accounts.Identifiers;

namespace Beacon.Domain.Accounts.Identity;

public sealed record UserIdentifierHold
{
    public UserIdentifierHold(UserIdentifier identifier, AccountIdentifier previousHolder, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(previousHolder);

        Identifier = identifier;
        PreviousHolder = previousHolder;
        ExpiresAt = expiresAt;
    }

    public UserIdentifier Identifier { get; }
    public AccountIdentifier PreviousHolder { get; }
    public DateTimeOffset ExpiresAt { get; }
    public bool RedirectEnabled { get; init; }

    public AccountIdentifier? ResolveRedirect(DateTimeOffset now) =>
        RedirectEnabled && now < ExpiresAt ? PreviousHolder : null;
}

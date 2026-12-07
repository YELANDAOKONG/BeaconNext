namespace Beacon.Domain.Accounts.Identifiers;

public sealed record AccountIdentifier
{
    public AccountIdentifier(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("Account ID requires a nonempty GUID.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }
}

namespace Beacon.Domain.Accounts.Identifiers;

public sealed record UserIdentifier
{
    private const int MinimumLength = 3;
    private const int MaximumLength = 20;

    public UserIdentifier(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length is < MinimumLength or > MaximumLength)
        {
            throw new ArgumentException($"User ID must contain {MinimumLength} to {MaximumLength} characters.", nameof(value));
        }

        var hasLetterOrDigit = false;

        foreach (var character in value)
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                hasLetterOrDigit = true;
            }
            else if (character != '_')
            {
                throw new ArgumentException("User ID can contain only ASCII letters, digits, and underscores.", nameof(value));
            }
        }

        if (!hasLetterOrDigit)
        {
            throw new ArgumentException("User ID must contain at least one letter or digit.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public bool Equals(UserIdentifier? other) =>
        other is not null && StringComparer.OrdinalIgnoreCase.Equals(Value, other.Value);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);
}

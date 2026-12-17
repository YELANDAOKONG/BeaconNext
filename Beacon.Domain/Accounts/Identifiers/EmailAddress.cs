using System.Net.Mail;

namespace Beacon.Domain.Accounts.Identifiers;

public sealed record EmailAddress
{
    public EmailAddress(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var trimmed = value.Trim();
        if (trimmed.Any(char.IsControl) || !MailAddress.TryCreate(trimmed, out var address)
            || address.Address != trimmed)
        {
            throw new ArgumentException("A single email address is required.", nameof(value));
        }

        Value = trimmed;
        Domain = address.Host;
    }

    public string Value { get; }
    public string Domain { get; }

    public bool Equals(EmailAddress? other) =>
        other is not null && StringComparer.OrdinalIgnoreCase.Equals(Value, other.Value);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);
}

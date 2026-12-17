using System.Text.RegularExpressions;

using Beacon.Domain.Accounts.Identifiers;

namespace Beacon.Domain.Registration;

public sealed class EmailDomainPolicy
{
    private readonly EmailDomainRule[]? _allowlist;
    private readonly EmailDomainRule[]? _blocklist;

    public EmailDomainPolicy(IEnumerable<EmailDomainRule>? allowlist = null, IEnumerable<EmailDomainRule>? blocklist = null)
    {
        _allowlist = allowlist?.ToArray();
        _blocklist = blocklist?.ToArray();
    }

    public bool Allows(EmailAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        try
        {
            return (_allowlist is null || _allowlist.Any(rule => rule.Matches(address.Domain)))
                && _blocklist?.Any(rule => rule.Matches(address.Domain)) != true;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}

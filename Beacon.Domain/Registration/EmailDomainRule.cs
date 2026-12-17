using System.Text.RegularExpressions;

namespace Beacon.Domain.Registration;

public sealed record EmailDomainRule
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);
    private readonly Regex? _regex;

    private EmailDomainRule(string pattern, Regex? regex = null)
    {
        Pattern = pattern;
        _regex = regex;
    }

    public string Pattern { get; }

    public static EmailDomainRule Domain(string pattern)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        var host = pattern.StartsWith("*.", StringComparison.Ordinal) ? pattern[2..] : pattern;
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            throw new ArgumentException("An exact domain or wildcard domain is required.", nameof(pattern));
        }

        return new EmailDomainRule(pattern);
    }

    public static EmailDomainRule RegularExpression(string pattern)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        var regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
        return new EmailDomainRule(pattern, regex);
    }

    internal bool Matches(string domain)
    {
        if (_regex is not null)
        {
            return _regex.IsMatch(domain);
        }

        if (Pattern.StartsWith("*.", StringComparison.Ordinal))
        {
            return domain.Length > Pattern.Length - 1 && domain.EndsWith(Pattern[1..], StringComparison.OrdinalIgnoreCase);
        }

        return domain.Equals(Pattern, StringComparison.OrdinalIgnoreCase);
    }
}

using Xunit;

using Beacon.Domain.Accounts.Identifiers;

namespace Beacon.Domain.Tests.Accounts.Identifiers;

public sealed class AccountIdentifierTests
{
    [Fact]
    public void Constructor_WithNonemptyGuid_PreservesValue()
    {
        var value = Guid.NewGuid();
        var accountIdentifier = new AccountIdentifier(value);

        Assert.Equal(value, accountIdentifier.Value);
    }

    [Fact]
    public void Constructor_WithEmptyGuid_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>("value", () => new AccountIdentifier(Guid.Empty));
    }
}

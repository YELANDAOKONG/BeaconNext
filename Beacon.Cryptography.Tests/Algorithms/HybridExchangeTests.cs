using System.Security.Cryptography;

using Beacon.Cryptography.Algorithms;

namespace Beacon.Cryptography.Tests.Algorithms;

public sealed class HybridExchangeTests
{
    private const int ComponentKeySize = HybridExchange.SharedKeyLength / 2;
    private const int PointSize = 97;
    private const int DhSize = 384;
    private const int CoefficientPairSize = 3;

    [Fact]
    public void Decapsulate_ValidPacket_DerivesMatchingKeyOnlyOnce()
    {
        var recipient = new HybridExchange();
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = HybridExchange.Encapsulate(recipient.ExportPublicKey(), sent);
        recipient.Decapsulate(packet, received);
        Assert.True(CryptographicOperations.FixedTimeEquals(sent, received));
        Assert.Throws<InvalidOperationException>(() => recipient.Decapsulate(packet, received));
    }

    [Fact]
    public void Decapsulate_ModifiedKemCiphertext_DerivesDifferentKey()
    {
        var recipient = new HybridExchange();
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = HybridExchange.Encapsulate(recipient.ExportPublicKey(), sent);
        packet[^1] ^= 1;
        recipient.Decapsulate(packet, received);
        Assert.False(CryptographicOperations.FixedTimeEquals(sent, received));
    }

    [Theory]
    [InlineData(1, PointSize - 1)]
    [InlineData(PointSize, DhSize)]
    [InlineData(PointSize + DhSize, CoefficientPairSize)]
    public void Encapsulate_InvalidPublicComponent_ThrowsArgumentException(int offset, int length)
    {
        var key = new HybridExchange().ExportPublicKey();
        key.AsSpan(offset, length).Fill(byte.MaxValue);
        var output = new byte[HybridExchange.SharedKeyLength];
        Assert.ThrowsAny<ArgumentException>(() => HybridExchange.Encapsulate(key, output));
    }

    [Fact]
    public void Encapsulate_InvalidPointPrefix_RejectsPublicKey()
    {
        var key = new HybridExchange().ExportPublicKey();
        key[0] = 0;
        var output = new byte[HybridExchange.SharedKeyLength];
        Assert.Throws<ArgumentException>(() => HybridExchange.Encapsulate(key, output));
    }

    [Fact]
    public void Decapsulate_TruncatedPacket_DoesNotConsumeRecipient()
    {
        var recipient = new HybridExchange();
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = HybridExchange.Encapsulate(recipient.ExportPublicKey(), sent);
        var error = Assert.Throws<ArgumentException>(() => recipient.Decapsulate(packet[..^1], received));
        Assert.Equal("encapsulation", error.ParamName);
        recipient.Decapsulate(packet, received);
        Assert.True(CryptographicOperations.FixedTimeEquals(sent, received));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decapsulate_ExplicitDomain_MatchesOnlyWithinDomain(bool sameDomain)
    {
        var recipient = new HybridExchange();
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = HybridExchange.Encapsulate(recipient.ExportPublicKey(), sent, "session"u8);
        recipient.Decapsulate(packet, received, sameDomain ? "session"u8 : "session\0"u8);
        Assert.False(CryptographicOperations.FixedTimeEquals(
            sent.AsSpan(0, ComponentKeySize), sent.AsSpan(ComponentKeySize)));
        Assert.Equal(sameDomain, CryptographicOperations.FixedTimeEquals(
            sent.AsSpan(0, ComponentKeySize), received.AsSpan(0, ComponentKeySize)));
        Assert.Equal(sameDomain, CryptographicOperations.FixedTimeEquals(
            sent.AsSpan(ComponentKeySize), received.AsSpan(ComponentKeySize)));
    }

    [Fact]
    public void Decapsulate_InvalidPoint_ConsumesRecipientAcrossDomains()
    {
        var recipient = new HybridExchange();
        var output = new byte[HybridExchange.SharedKeyLength];
        var packet = HybridExchange.Encapsulate(recipient.ExportPublicKey(), output, "session"u8);
        var invalid = packet.ToArray();
        invalid[0] = 0;
        Assert.ThrowsAny<ArgumentException>(() => recipient.Decapsulate(invalid, output, "other"u8));
        Assert.Throws<InvalidOperationException>(() => recipient.Decapsulate(packet, output, "session"u8));
    }
}

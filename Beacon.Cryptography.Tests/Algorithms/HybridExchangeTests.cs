using System.Security.Cryptography;

using Beacon.Cryptography.Algorithms;

namespace Beacon.Cryptography.Tests.Algorithms;

public sealed class HybridExchangeTests
{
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
}

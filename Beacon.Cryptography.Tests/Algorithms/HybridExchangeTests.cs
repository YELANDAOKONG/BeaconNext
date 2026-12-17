using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;

using Beacon.Cryptography.Algorithms;
using Beacon.Cryptography.Keys.Exchanges;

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
        var pair = new HybridExchangeKeyGenerator().GenerateKeyPair();
        var recipient = CreateRecipient(pair.Private);
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = Encapsulate(Export(pair.Public), sent);
        recipient.Decapsulate(packet, received);
        Assert.True(CryptographicOperations.FixedTimeEquals(sent, received));
        Assert.Throws<InvalidOperationException>(() => recipient.Decapsulate(packet, received));
    }

    [Fact]
    public void Decapsulate_ModifiedKemCiphertext_DerivesDifferentKey()
    {
        var pair = new HybridExchangeKeyGenerator().GenerateKeyPair();
        var recipient = CreateRecipient(pair.Private);
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = Encapsulate(Export(pair.Public), sent);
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
        var key = GeneratePublicKey();
        key.AsSpan(offset, length).Fill(byte.MaxValue);
        var output = new byte[HybridExchange.SharedKeyLength];
        Assert.ThrowsAny<ArgumentException>(() => Encapsulate(key, output));
    }

    [Fact]
    public void Encapsulate_InvalidPointPrefix_RejectsPublicKey()
    {
        var key = GeneratePublicKey();
        key[0] = 0;
        var output = new byte[HybridExchange.SharedKeyLength];
        Assert.Throws<ArgumentException>(() => Encapsulate(key, output));
    }

    [Fact]
    public void Decapsulate_TruncatedPacket_DoesNotConsumeRecipient()
    {
        var pair = new HybridExchangeKeyGenerator().GenerateKeyPair();
        var recipient = CreateRecipient(pair.Private);
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = Encapsulate(Export(pair.Public), sent);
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
        var pair = new HybridExchangeKeyGenerator().GenerateKeyPair();
        var recipient = CreateRecipient(pair.Private, sameDomain ? "session"u8 : "session\0"u8);
        var sent = new byte[HybridExchange.SharedKeyLength];
        var received = new byte[sent.Length];
        var packet = Encapsulate(Export(pair.Public), sent, "session"u8);
        recipient.Decapsulate(packet, received);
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
        var pair = new HybridExchangeKeyGenerator().GenerateKeyPair();
        var recipient = CreateRecipient(pair.Private);
        var output = new byte[HybridExchange.SharedKeyLength];
        var packet = Encapsulate(Export(pair.Public), output, "session"u8);
        var invalid = packet.ToArray();
        invalid[0] = 0;
        Assert.ThrowsAny<ArgumentException>(() => recipient.Decapsulate(invalid, output));
        var retry = CreateRecipient(pair.Private, "session"u8);
        Assert.Throws<InvalidOperationException>(() => retry.Decapsulate(packet, output));
    }

    [Fact]
    public void Init_WrongRole_ClearsPreviousKey()
    {
        var pair = new HybridExchangeKeyGenerator().GenerateKeyPair();
        IKemEncapsulator sender = new HybridExchange();
        sender.Init(pair.Public);
        Assert.Throws<ArgumentException>(() => sender.Init(pair.Private));
        Assert.Throws<InvalidOperationException>(() =>
            sender.Encapsulate(new byte[sender.EncapsulationLength], new byte[sender.SecretLength]));
        IKemDecapsulator recipient = new HybridExchange();
        Assert.Throws<ArgumentException>(() => recipient.Init(pair.Public));
    }

    [Fact]
    public void Encapsulate_ArrayOffsets_UsesOnlyRequestedRanges()
    {
        const int offset = 1;
        IAsymmetricCipherKeyPairGenerator generator = new HybridExchangeKeyGenerator();
        var pair = generator.GenerateKeyPair();
        IKemEncapsulator sender = new HybridExchange();
        sender.Init(pair.Public);
        var recipient = CreateRecipient(pair.Private);
        var packet = new byte[offset + sender.EncapsulationLength];
        var sent = new byte[offset + sender.SecretLength];
        var received = new byte[offset + recipient.SecretLength];
        sender.Encapsulate(packet, offset, sender.EncapsulationLength, sent, offset, sender.SecretLength);
        recipient.Decapsulate(packet, offset, recipient.EncapsulationLength, received, offset, recipient.SecretLength);
        Assert.Equal(0, packet[0]);
        Assert.Equal(0, sent[0]);
        Assert.True(CryptographicOperations.FixedTimeEquals(sent, received));
    }

    private static byte[] GeneratePublicKey() => Export(new HybridExchangeKeyGenerator().GenerateKeyPair().Public);

    private static byte[] Export(AsymmetricKeyParameter key) =>
        ((HybridExchangeKeyParameters)key).ExportPublicKey();

    private static IKemDecapsulator CreateRecipient(AsymmetricKeyParameter key, ReadOnlySpan<byte> domain = default)
    {
        IKemDecapsulator recipient = new HybridExchange(domain);
        recipient.Init(key);
        return recipient;
    }

    private static byte[] Encapsulate(byte[] key, byte[] output, ReadOnlySpan<byte> domain = default)
    {
        IKemEncapsulator sender = new HybridExchange(domain);
        sender.Init(HybridExchangeKeyParameters.FromPublicKey(key));
        var packet = new byte[sender.EncapsulationLength];
        sender.Encapsulate(packet, output);
        return packet;
    }
}

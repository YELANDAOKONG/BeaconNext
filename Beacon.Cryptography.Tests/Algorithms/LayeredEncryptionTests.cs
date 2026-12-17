using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;

using Beacon.Cryptography.Algorithms;

namespace Beacon.Cryptography.Tests.Algorithms;

public sealed class LayeredEncryptionTests
{
    private const int AesKeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    [Theory]
    [InlineData(0)]
    [InlineData(16)]
    [InlineData(1025)]
    public void Decrypt_AuthenticatedPayload_RequiresBothKeysAndAssociatedData(int size)
    {
        var key = LayeredEncryption.GenerateKey();
        var data = RandomNumberGenerator.GetBytes(size);
        var encrypted = LayeredEncryption.Encrypt(key, data, "context"u8);
        Assert.Equal(size + LayeredEncryption.Overhead, encrypted.Length);
        using var aes = new AesGcm(key.AsSpan(0, AesKeySize), TagSize);
        var inner = new byte[encrypted.Length - NonceSize - TagSize];
        aes.Decrypt(encrypted.AsSpan(0, NonceSize), encrypted.AsSpan(NonceSize, inner.Length),
            encrypted.AsSpan(encrypted.Length - TagSize), inner, "context"u8);
        Assert.Equal(data, LayeredEncryption.Decrypt(key, encrypted, "context"u8));
        Assert.Throws<CryptographicException>(() => LayeredEncryption.Decrypt(key, encrypted));
        foreach (var index in new[] { 0, key.Length - 1 })
        {
            var wrong = key.ToArray();
            wrong[index] ^= 1;
            Assert.Throws<CryptographicException>(() => LayeredEncryption.Decrypt(wrong, encrypted, "context"u8));
        }

        encrypted[^1] ^= 1;
        Assert.Throws<CryptographicException>(() => LayeredEncryption.Decrypt(key, encrypted, "context"u8));
    }

    [Fact]
    public void Decrypt_OppositeDirectionInAssociatedData_RejectsCiphertext()
    {
        var key = LayeredEncryption.GenerateKey();
        var ciphertext = LayeredEncryption.Encrypt(key, "payload"u8, "client-to-server"u8);
        Assert.Throws<CryptographicException>(() =>
            LayeredEncryption.Decrypt(key, ciphertext, "server-to-client"u8));
    }

    [Fact]
    public void DoFinal_ChunkedInput_InteroperatesWithOneShotCalls()
    {
        var key = LayeredEncryption.GenerateKey();
        using var cipher = new LayeredEncryption();
        IAeadCipher aead = cipher;
        aead.Init(true, new KeyParameter(key));
        aead.ProcessAadByte((byte)'a');
        aead.ProcessAadBytes("bc"u8);
        Assert.Equal(0, aead.ProcessByte((byte)'x', Span<byte>.Empty));
        Assert.Equal(0, aead.ProcessBytes("yz"u8, Span<byte>.Empty));
        var packet = new byte[aead.GetOutputSize(0)];
        Assert.Equal(packet.Length, aead.DoFinal(packet, 0));
        Assert.Equal(packet[^TagSize..], aead.GetMac());
        Assert.Equal("xyz"u8.ToArray(), LayeredEncryption.Decrypt(key, packet, "abc"u8));

        aead.Init(false, new KeyParameter(key));
        aead.ProcessAadBytes("abc"u8);
        var output = new byte[aead.GetOutputSize(packet.Length)];
        Assert.Equal(0, aead.ProcessBytes(packet, 0, packet.Length, output, 0));
        Assert.Equal(output.Length, aead.DoFinal(output));
        Assert.Equal("xyz"u8.ToArray(), output);
    }

    [Fact]
    public void DoFinal_InvalidInnerKey_ReleasesNoPlaintext()
    {
        var key = LayeredEncryption.GenerateKey();
        var packet = LayeredEncryption.Encrypt(key, "payload"u8);
        key[^1] ^= 1;
        using var cipher = new LayeredEncryption();
        IAeadCipher aead = cipher;
        aead.Init(false, new KeyParameter(key));
        var output = new byte[aead.GetOutputSize(packet.Length)];
        Assert.Equal(0, aead.ProcessBytes(packet, output));
        Assert.Throws<InvalidCipherTextException>(() => aead.DoFinal(output));
        Assert.Equal(new byte[output.Length], output);
        Assert.Empty(aead.GetMac());
    }

    [Fact]
    public void Init_InvalidKey_DiscardsPreviousState()
    {
        using var cipher = new LayeredEncryption();
        cipher.Init(true, new KeyParameter(LayeredEncryption.GenerateKey()));
        cipher.ProcessAadByte(1);
        cipher.ProcessByte(1, Span<byte>.Empty);
        Assert.Throws<ArgumentException>(() => cipher.Init(true, new KeyParameter(new byte[AesKeySize])));
        Assert.Throws<InvalidOperationException>(() => cipher.DoFinal(new byte[LayeredEncryption.Overhead + 1]));
        cipher.Init(true, new KeyParameter(LayeredEncryption.GenerateKey()));
        Assert.Equal(LayeredEncryption.Overhead, cipher.GetOutputSize(0));
    }
}

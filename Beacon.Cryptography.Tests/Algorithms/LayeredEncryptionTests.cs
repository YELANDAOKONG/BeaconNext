using System.Security.Cryptography;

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
}

using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace Beacon.Cryptography.Algorithms;

public static class LayeredEncryption
{
    private const int KeySize = 32;
    private const int GcmNonceSize = 12;
    private const int EaxNonceSize = 16;
    private const int TagSize = 16;
    public const int KeyLength = 2 * KeySize;
    public const int Overhead = GcmNonceSize + EaxNonceSize + 2 * TagSize;

    public static byte[] GenerateKey() => new SecureRandom().GenerateSeed(KeyLength);

    public static byte[] Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> plaintext,
        ReadOnlySpan<byte> associatedData = default)
    {
        ValidateKey(key);
        var random = new SecureRandom();
        var gcmNonce = new byte[GcmNonceSize];
        var eaxNonce = new byte[EaxNonceSize];
        random.NextBytes(gcmNonce);
        random.NextBytes(eaxNonce);
        var inner = Transform(new EaxBlockCipher(new TwofishEngine()), true,
            key[KeySize..], eaxNonce, plaintext, associatedData);
        var outer = Transform(new GcmBlockCipher(new AesEngine()), true,
            key[..KeySize], gcmNonce, [.. eaxNonce, .. inner], associatedData);
        return [.. gcmNonce, .. outer];
    }

    public static byte[] Decrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> ciphertext,
        ReadOnlySpan<byte> associatedData = default)
    {
        ValidateKey(key);
        if (ciphertext.Length < Overhead)
        {
            throw new CryptographicException("Invalid ciphertext.");
        }

        var inner = Transform(new GcmBlockCipher(new AesEngine()), false,
            key[..KeySize], ciphertext[..GcmNonceSize], ciphertext[GcmNonceSize..], associatedData);
        return Transform(new EaxBlockCipher(new TwofishEngine()), false,
            key[KeySize..], inner.AsSpan(0, EaxNonceSize), inner.AsSpan(EaxNonceSize), associatedData);
    }

    private static void ValidateKey(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeyLength)
        {
            throw new ArgumentException("Two independent 256-bit keys are required.", nameof(key));
        }
    }

    private static byte[] Transform(IAeadBlockCipher cipher, bool encrypt, ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> input, ReadOnlySpan<byte> aad)
    {
        cipher.Init(encrypt, new AeadParameters(new KeyParameter(key), TagSize * 8, nonce.ToArray(), aad.ToArray()));
        var output = new byte[cipher.GetOutputSize(input.Length)];
        try
        {
            var written = cipher.ProcessBytes(input, output);
            cipher.DoFinal(output.AsSpan(written));
            return output;
        }
        catch (InvalidCipherTextException)
        {
            CryptographicOperations.ZeroMemory(output);
            throw new CryptographicException("Invalid ciphertext.");
        }
    }
}

using System.Buffers;
using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace Beacon.Cryptography.Algorithms;

public sealed class LayeredEncryption : IAeadCipher, IDisposable
{
    private const int KeySize = 32;
    private const int GcmNonceSize = 12;
    private const int EaxNonceSize = 16;
    private const int TagSize = 16;
    public const int KeyLength = 2 * KeySize;
    public const int Overhead = GcmNonceSize + EaxNonceSize + 2 * TagSize;

    private readonly ArrayBufferWriter<byte> _input = new();
    private readonly ArrayBufferWriter<byte> _aad = new();
    private byte[]? _key;
    private byte[] _mac = [];
    private bool _encrypt;
    private bool _disposed;

    public string AlgorithmName => "AES-256-GCM/Twofish-256-EAX";

    public void Init(bool forEncryption, ICipherParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ClearKey();
        Reset();
        if (parameters is not KeyParameter key || key.KeyLength != KeyLength)
        {
            throw new ArgumentException("Expected a 64-byte key. Nonces are carried in the ciphertext.", nameof(parameters));
        }

        _key = key.GetKey();
        _encrypt = forEncryption;
    }

    public void ProcessAadByte(byte input) => ProcessAadBytes([input]);

    public void ProcessAadBytes(byte[] input, int inOff, int len) => ProcessAadBytes(input.AsSpan(inOff, len));

    public void ProcessAadBytes(ReadOnlySpan<byte> input)
    {
        EnsureInitialized();
        _aad.Write(input);
    }

    public int ProcessByte(byte input, byte[] output, int outOff) => ProcessByte(input, output.AsSpan(outOff));

    public int ProcessByte(byte input, Span<byte> output) => ProcessBytes([input], output);

    public int ProcessBytes(byte[] input, int inOff, int len, byte[] output, int outOff) =>
        ProcessBytes(input.AsSpan(inOff, len), output.AsSpan(outOff));

    public int ProcessBytes(ReadOnlySpan<byte> input, Span<byte> output)
    {
        EnsureInitialized();
        // Neither layer may release plaintext before both authentication checks finish.
        _input.Write(input);
        return 0;
    }

    public int GetUpdateOutputSize(int len)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(len);
        return 0;
    }

    public int GetOutputSize(int len)
    {
        EnsureInitialized();
        ArgumentOutOfRangeException.ThrowIfNegative(len);
        var size = checked(_input.WrittenCount + len);
        return _encrypt ? checked(size + Overhead) : Math.Max(0, size - Overhead);
    }

    public int DoFinal(byte[] output, int outOff) => DoFinal(output.AsSpan(outOff));

    public int DoFinal(Span<byte> output)
    {
        if (output.Length < GetOutputSize(0))
        {
            throw new OutputLengthException("Output buffer is too short.");
        }

        _mac = [];
        try
        {
            var result = _encrypt
                ? Encrypt(_key, _input.WrittenSpan, _aad.WrittenSpan)
                : Decrypt(_key, _input.WrittenSpan, _aad.WrittenSpan);
            try
            {
                ReadOnlySpan<byte> ciphertext = _encrypt ? result : _input.WrittenSpan;
                _mac = ciphertext[^TagSize..].ToArray();
                result.CopyTo(output);
                return result.Length;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(result);
            }
        }
        catch (CryptographicException error)
        {
            throw new InvalidCipherTextException("Invalid ciphertext.", error);
        }
        finally
        {
            _input.Clear();
            _aad.Clear();
        }
    }

    public byte[] GetMac() => _mac.ToArray();

    public void Reset()
    {
        _input.Clear();
        _aad.Clear();
        _mac = [];
    }

    private void EnsureInitialized()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_key is null)
        {
            throw new InvalidOperationException("Initialize the cipher before use.");
        }
    }

    private void ClearKey()
    {
        if (_key is not null)
        {
            CryptographicOperations.ZeroMemory(_key);
            _key = null;
        }
    }

    public void Dispose()
    {
        Reset();
        ClearKey();
        _disposed = true;
    }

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

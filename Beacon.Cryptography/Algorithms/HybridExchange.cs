using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Kems;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities;

using Beacon.Cryptography.Keys;

namespace Beacon.Cryptography.Algorithms;

public sealed class HybridExchange
{
    private static ReadOnlySpan<byte> Suite =>
        "Beacon/Exchange/ECDHE-P384/FFDHE3072/ML-KEM-768/HKDF-SHA512"u8;

    private const int AesKeySize = 32;
    private const int DhSize = 3072 / 8;
    private const int ClassicalSize = P384KeyEncoding.PublicKeySize + DhSize;
    private const int MlSecretSize = 32;
    private const int MlCiphertextSize = 1088;
    private const int MlPublicSize = 1184;
    public const int PublicKeyLength = ClassicalSize + MlPublicSize;
    public const int EncapsulationLength = ClassicalSize + MlCiphertextSize;
    public const int SharedKeyLength = LayeredEncryption.KeyLength;
    private static readonly DHParameters _group = DHStandardGroups.rfc7919_ffdhe3072;
    private static readonly MLKemParameters _mlParameters = MLKemParameters.ml_kem_768;
    private readonly AsymmetricCipherKeyPair _ec;
    private readonly AsymmetricCipherKeyPair _dh;
    private readonly AsymmetricCipherKeyPair _ml;
    private int _used;

    public HybridExchange()
    {
        var random = new SecureRandom();
        _ec = P384KeyGenerator.Generate(random);
        _dh = GenerateDh(random);
        var generator = new MLKemKeyPairGenerator();
        generator.Init(new MLKemKeyGenerationParameters(random, _mlParameters));
        _ml = generator.GenerateKeyPair();
    }

    public byte[] ExportPublicKey() =>
        [.. EncodeClassical(_ec, _dh), .. ((MLKemPublicKeyParameters)_ml.Public).GetEncoded()];

    public static byte[] Encapsulate(ReadOnlySpan<byte> publicKey, Span<byte> sharedKey,
        ReadOnlySpan<byte> domain = default)
    {
        if (publicKey.Length != PublicKeyLength)
        {
            throw new ArgumentException("Invalid public key length.", nameof(publicKey));
        }

        ValidateSharedKey(sharedKey);
        var recipient = publicKey.ToArray();
        var random = new SecureRandom();
        var ec = P384KeyGenerator.Generate(random);
        var dh = GenerateDh(random);
        var packet = new byte[EncapsulationLength];
        EncodeClassical(ec, dh).CopyTo(packet, 0);
        var kem = new MLKemEncapsulator(_mlParameters);
        kem.Init(MLKemPublicKeyParameters.FromEncoding(_mlParameters, recipient[ClassicalSize..]));
        Span<byte> secret = stackalloc byte[MlSecretSize];
        try
        {
            kem.Encapsulate(packet.AsSpan(ClassicalSize), secret);
            Derive(ec, dh, recipient, secret, recipient, packet, sharedKey, domain);
            return packet;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    public void Decapsulate(ReadOnlySpan<byte> encapsulation, Span<byte> sharedKey,
        ReadOnlySpan<byte> domain = default)
    {
        if (encapsulation.Length != EncapsulationLength)
        {
            throw new ArgumentException("Invalid encapsulation length.", nameof(encapsulation));
        }

        ValidateSharedKey(sharedKey);
        if (Interlocked.Exchange(ref _used, 1) != 0)
        {
            throw new InvalidOperationException("The exchange was already used.");
        }

        var packet = encapsulation.ToArray();
        var kem = new MLKemDecapsulator(_mlParameters);
        kem.Init(_ml.Private);
        Span<byte> secret = stackalloc byte[MlSecretSize];
        try
        {
            kem.Decapsulate(packet.AsSpan(ClassicalSize), secret);
            Derive(_ec, _dh, packet, secret, ExportPublicKey(), packet, sharedKey, domain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static void ValidateSharedKey(Span<byte> sharedKey)
    {
        if (sharedKey.Length != SharedKeyLength)
        {
            throw new ArgumentException("Invalid shared key length.", nameof(sharedKey));
        }
    }

    private static AsymmetricCipherKeyPair GenerateDh(SecureRandom random)
    {
        var generator = new DHKeyPairGenerator();
        generator.Init(new DHKeyGenerationParameters(random, _group));
        return generator.GenerateKeyPair();
    }

    private static byte[] EncodeClassical(AsymmetricCipherKeyPair ec, AsymmetricCipherKeyPair dh) =>
        [.. P384KeyEncoding.EncodePublicKey((ECPublicKeyParameters)ec.Public),
            .. BigIntegers.AsUnsignedByteArray(DhSize, ((DHPublicKeyParameters)dh.Public).Y)];

    private static void Derive(AsymmetricCipherKeyPair ec, AsymmetricCipherKeyPair dh, byte[] peer,
        ReadOnlySpan<byte> secret, byte[] recipient, byte[] packet, Span<byte> sharedKey,
        ReadOnlySpan<byte> domain)
    {
        var ecPeer = P384KeyEncoding.DecodePublicKey(peer.AsSpan(0, P384KeyEncoding.PublicKeySize));
        var dhPeer = new DHPublicKeyParameters(new BigInteger(1, peer, P384KeyEncoding.PublicKeySize, DhSize), _group);
        var ecdh = new ECDHBasicAgreement();
        ecdh.Init(ec.Private);
        var ffdhe = new DHBasicAgreement();
        ffdhe.Init(dh.Private);
        var input = new byte[P384KeyEncoding.FieldSize + DhSize + MlSecretSize];
        try
        {
            BigIntegers.AsUnsignedByteArray(ecdh.CalculateAgreement(ecPeer), input, 0, P384KeyEncoding.FieldSize);
            BigIntegers.AsUnsignedByteArray(ffdhe.CalculateAgreement(dhPeer), input, P384KeyEncoding.FieldSize, DhSize);
            secret.CopyTo(input.AsSpan(P384KeyEncoding.FieldSize + DhSize));
            var prefix = HybridDomain.CreatePrefix(Suite, domain, recipient);
            DeriveKey(input, [.. prefix, .. packet, .. "AES-256-GCM"u8], sharedKey[..AesKeySize]);
            DeriveKey(input, [.. prefix, .. packet, .. "Twofish-256-EAX"u8], sharedKey[AesKeySize..]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }

    private static void DeriveKey(byte[] input, byte[] info, Span<byte> output)
    {
        var hkdf = new HkdfBytesGenerator(new Sha512Digest());
        hkdf.Init(new HkdfParameters(input, null, info));
        hkdf.GenerateBytes(output);
    }
}

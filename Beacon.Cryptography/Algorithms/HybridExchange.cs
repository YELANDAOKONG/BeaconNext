using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Kems;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities;

using Beacon.Cryptography.Keys;
using Beacon.Cryptography.Keys.Exchanges;

namespace Beacon.Cryptography.Algorithms;

public sealed class HybridExchange : IKemEncapsulator, IKemDecapsulator
{
    private static ReadOnlySpan<byte> Suite =>
        "Beacon/Exchange/ECDHE-P384/FFDHE3072/ML-KEM-768/HKDF-SHA512"u8;

    private const int AesKeySize = 32;
    private const int DhSize = HybridExchangeKeyParameters.DhSize;
    private const int ClassicalSize = HybridExchangeKeyParameters.ClassicalSize;
    private const int MlSecretSize = 32;
    private const int MlCiphertextSize = 1088;
    public const int PublicKeyLength = HybridExchangeKeyParameters.PublicKeyLength;
    public const int EncapsulationLength = ClassicalSize + MlCiphertextSize;
    public const int SharedKeyLength = LayeredEncryption.KeyLength;
    private readonly byte[] _domain;
    private HybridExchangeKeyParameters? _key;

    public HybridExchange(ReadOnlySpan<byte> domain = default)
    {
        _domain = domain.ToArray();
    }

    int IKemEncapsulator.EncapsulationLength => EncapsulationLength;
    int IKemDecapsulator.EncapsulationLength => EncapsulationLength;
    public int SecretLength => SharedKeyLength;

    void IKemEncapsulator.Init(ICipherParameters parameters) => Initialize(parameters, false);

    void IKemDecapsulator.Init(ICipherParameters parameters) => Initialize(parameters, true);

    private void Initialize(ICipherParameters parameters, bool requirePrivate)
    {
        _key = null;
        if (parameters is not HybridExchangeKeyParameters key || key.IsPrivate != requirePrivate)
        {
            throw new ArgumentException("Expected a hybrid exchange key matching the operation.", nameof(parameters));
        }

        _key = key;
    }

    public void Encapsulate(byte[] encapsulation, int encOff, int encLen, byte[] secret, int secOff, int secLen) =>
        Encapsulate(encapsulation.AsSpan(encOff, encLen), secret.AsSpan(secOff, secLen));

    public void Encapsulate(Span<byte> encapsulation, Span<byte> sharedKey)
    {
        if (_key is not { IsPrivate: false } key)
        {
            throw new InvalidOperationException("Initialize with the recipient public key before encapsulation.");
        }

        ValidateLengths(encapsulation, sharedKey);
        if (encapsulation.Overlaps(sharedKey))
        {
            throw new ArgumentException("Output buffers must not overlap.", nameof(sharedKey));
        }

        var random = new SecureRandom();
        var ec = P384KeyGenerator.Generate(random);
        var dh = HybridExchangeKeyGenerator.GenerateDh(random);
        var packet = new byte[EncapsulationLength];
        HybridExchangeKeyParameters.EncodeClassical(ec.Public, dh.Public).CopyTo(packet, 0);
        var kem = new MLKemEncapsulator(HybridExchangeKeyParameters.MlParameters);
        kem.Init(key.Ml);
        Span<byte> secret = stackalloc byte[MlSecretSize];
        try
        {
            kem.Encapsulate(packet.AsSpan(ClassicalSize), secret);
            Derive(ec.Private, dh.Private, key.Ec, key.Dh, secret, key.ExportPublicKey(), packet, sharedKey);
            packet.CopyTo(encapsulation);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    public void Decapsulate(byte[] encapsulation, int encOff, int encLen, byte[] secret, int secOff, int secLen) =>
        Decapsulate(encapsulation.AsSpan(encOff, encLen), secret.AsSpan(secOff, secLen));

    public void Decapsulate(ReadOnlySpan<byte> encapsulation, Span<byte> sharedKey)
    {
        if (_key is not { IsPrivate: true } key)
        {
            throw new InvalidOperationException("Initialize with the recipient private key before decapsulation.");
        }

        ValidateLengths(encapsulation, sharedKey);
        key.Consume();
        var packet = encapsulation.ToArray();
        var (ec, dh) = HybridExchangeKeyParameters.DecodeClassical(packet);
        var kem = new MLKemDecapsulator(HybridExchangeKeyParameters.MlParameters);
        kem.Init(key.Ml);
        Span<byte> secret = stackalloc byte[MlSecretSize];
        try
        {
            kem.Decapsulate(packet.AsSpan(ClassicalSize), secret);
            Derive(key.Ec, key.Dh, ec, dh, secret, key.ExportPublicKey(), packet, sharedKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static void ValidateLengths(ReadOnlySpan<byte> encapsulation, Span<byte> sharedKey)
    {
        if (encapsulation.Length != EncapsulationLength)
        {
            throw new ArgumentException("Invalid encapsulation length.", nameof(encapsulation));
        }

        if (sharedKey.Length != SharedKeyLength)
        {
            throw new ArgumentException("Invalid shared key length.", nameof(sharedKey));
        }
    }

    private void Derive(AsymmetricKeyParameter ec, AsymmetricKeyParameter dh,
        AsymmetricKeyParameter ecPeer, AsymmetricKeyParameter dhPeer, ReadOnlySpan<byte> secret,
        byte[] recipient, byte[] packet, Span<byte> sharedKey)
    {
        var ecdh = new ECDHBasicAgreement();
        ecdh.Init(ec);
        var ffdhe = new DHBasicAgreement();
        ffdhe.Init(dh);
        var input = new byte[P384KeyEncoding.FieldSize + DhSize + MlSecretSize];
        try
        {
            BigIntegers.AsUnsignedByteArray(ecdh.CalculateAgreement(ecPeer), input, 0, P384KeyEncoding.FieldSize);
            BigIntegers.AsUnsignedByteArray(ffdhe.CalculateAgreement(dhPeer), input, P384KeyEncoding.FieldSize, DhSize);
            secret.CopyTo(input.AsSpan(P384KeyEncoding.FieldSize + DhSize));
            var prefix = HybridDomain.CreatePrefix(Suite, _domain, recipient);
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

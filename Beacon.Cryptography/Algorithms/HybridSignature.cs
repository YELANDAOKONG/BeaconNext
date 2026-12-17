using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;

using Beacon.Cryptography.Keys;

namespace Beacon.Cryptography.Algorithms;

public sealed class HybridSignature
{
    private const int RsaSize = 3072 / 8;
    private const int EcSignatureSize = 2 * P384KeyEncoding.FieldSize;
    private const int MlPublicSize = 1952;
    private const int MlSignatureSize = 3309;
    public const int PublicKeyLength = P384KeyEncoding.PublicKeySize + RsaSize + MlPublicSize;
    public const int SignatureLength = EcSignatureSize + RsaSize + MlSignatureSize;
    private const int PublicExponent = 65537;
    private const int PrimeCertainty = 128;
    private const int SaltSize = 64;

    private static readonly BigInteger _exponent = BigInteger.ValueOf(PublicExponent);
    private static readonly MLDsaParameters _mlParameters = MLDsaParameters.ml_dsa_65_with_sha512;
    private readonly AsymmetricCipherKeyPair _ec;
    private readonly AsymmetricCipherKeyPair _rsa;
    private readonly AsymmetricCipherKeyPair _ml;

    public HybridSignature()
    {
        var random = new SecureRandom();
        _ec = P384KeyGenerator.Generate(random);
        var rsa = new RsaKeyPairGenerator();
        rsa.Init(new RsaKeyGenerationParameters(_exponent, random, RsaSize * 8, PrimeCertainty));
        _rsa = rsa.GenerateKeyPair();
        var ml = new MLDsaKeyPairGenerator();
        ml.Init(new MLDsaKeyGenerationParameters(random, _mlParameters));
        _ml = ml.GenerateKeyPair();
    }

    public byte[] ExportPublicKey() =>
        [.. P384KeyEncoding.EncodePublicKey((ECPublicKeyParameters)_ec.Public),
            .. ((RsaKeyParameters)_rsa.Public).Modulus.ToByteArrayUnsigned(),
            .. ((MLDsaPublicKeyParameters)_ml.Public).GetEncoded()];

    public byte[] Sign(ReadOnlySpan<byte> message) =>
        [.. SignPart(Ecdsa(), _ec.Private, message), .. SignPart(RsaPss(), _rsa.Private, message),
            .. SignPart(new HashMLDsaSigner(_mlParameters, false), _ml.Private, message)];

    public static bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
    {
        if (publicKey.Length != PublicKeyLength || signature.Length != SignatureLength)
        {
            return false;
        }

        try
        {
            var ec = P384KeyEncoding.DecodePublicKey(publicKey[..P384KeyEncoding.PublicKeySize]);
            var modulus = new BigInteger(1, publicKey.Slice(P384KeyEncoding.PublicKeySize, RsaSize).ToArray());
            if (modulus.BitLength != RsaSize * 8)
            {
                return false;
            }

            var rsa = new RsaKeyParameters(false, modulus, _exponent);
            var ml = MLDsaPublicKeyParameters.FromEncoding(_mlParameters, publicKey[^MlPublicSize..].ToArray());
            return VerifyPart(Ecdsa(), ec, message, signature[..EcSignatureSize])
                && VerifyPart(RsaPss(), rsa, message, signature.Slice(EcSignatureSize, RsaSize))
                && VerifyPart(new HashMLDsaSigner(_mlParameters, false), ml, message, signature[^MlSignatureSize..]);
        }
        catch (Exception error) when (error is ArgumentException or CryptoException or ArithmeticException)
        {
            return false;
        }
    }

    private static ISigner Ecdsa() => new DsaDigestSigner(
        new ECDsaSigner(new HMacDsaKCalculator(new Sha512Digest())), new Sha512Digest(), PlainDsaEncoding.Instance);

    private static ISigner RsaPss() => new PssSigner(new RsaBlindedEngine(), new Sha512Digest(), SaltSize);

    private static byte[] SignPart(ISigner signer, AsymmetricKeyParameter key, ReadOnlySpan<byte> message)
    {
        signer.Init(true, key);
        signer.BlockUpdate(message);
        return signer.GenerateSignature();
    }

    private static bool VerifyPart(ISigner signer, AsymmetricKeyParameter key, ReadOnlySpan<byte> message,
        ReadOnlySpan<byte> signature)
    {
        signer.Init(false, key);
        signer.BlockUpdate(message);
        return signer.VerifySignature(signature.ToArray());
    }
}

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Signers;

using Beacon.Cryptography.Keys;
using Beacon.Cryptography.Keys.Signatures;

namespace Beacon.Cryptography.Algorithms;

public sealed class HybridSignature : ISigner
{
    private static ReadOnlySpan<byte> Suite =>
        "Beacon/Signature/ECDSA-P384/RSA-PSS-3072/HashML-DSA-65/SHA512"u8;

    private const int SaltSize = 64;
    private const int RsaSize = HybridSignatureKeyParameters.RsaSize;
    private const int EcSignatureSize = 2 * P384KeyEncoding.FieldSize;
    private const int MlSignatureSize = 3309;
    public const int PublicKeyLength = HybridSignatureKeyParameters.PublicKeyLength;
    public const int SignatureLength = EcSignatureSize + RsaSize + MlSignatureSize;

    private readonly byte[] _domain;
    private readonly ISigner _ec = new DsaDigestSigner(
        new ECDsaSigner(new HMacDsaKCalculator(new Sha512Digest())), new Sha512Digest(), PlainDsaEncoding.Instance);
    private readonly ISigner _rsa = new PssSigner(new RsaBlindedEngine(), new Sha512Digest(), SaltSize);
    private readonly ISigner _ml = new HashMLDsaSigner(HybridSignatureKeyParameters.MlParameters, false);
    private byte[]? _prefix;
    private bool _forSigning;

    public HybridSignature(ReadOnlySpan<byte> domain = default)
    {
        _domain = domain.ToArray();
    }

    public string AlgorithmName => System.Text.Encoding.ASCII.GetString(Suite);

    public int GetMaxSignatureSize() => SignatureLength;

    public void Init(bool forSigning, ICipherParameters parameters)
    {
        _prefix = null;
        if (parameters is not HybridSignatureKeyParameters key || key.IsPrivate != forSigning)
        {
            throw new ArgumentException("Expected a hybrid signature key matching the operation.", nameof(parameters));
        }

        _ec.Init(forSigning, key.Ec);
        _rsa.Init(forSigning, key.Rsa);
        _ml.Init(forSigning, key.Ml);
        _forSigning = forSigning;
        _prefix = HybridDomain.CreatePrefix(Suite, _domain, key.ExportPublicKey());
        Reset();
    }

    public void Reset()
    {
        if (_prefix is null)
        {
            return;
        }

        // Reset must restore the framing even after a failed verification.
        StartComponent(_ec, _prefix, "ECDSA\0"u8);
        StartComponent(_rsa, _prefix, "RSA-PSS\0"u8);
        StartComponent(_ml, _prefix, "HashML-DSA\0"u8);
    }

    private static void StartComponent(ISigner signer, byte[] prefix, ReadOnlySpan<byte> label)
    {
        signer.Reset();
        signer.BlockUpdate(prefix);
        signer.BlockUpdate(label);
    }

    public void Update(byte input) => BlockUpdate([input]);

    public void BlockUpdate(byte[] input, int inOff, int inLen) => BlockUpdate(input.AsSpan(inOff, inLen));

    public void BlockUpdate(ReadOnlySpan<byte> input)
    {
        if (_prefix is null)
        {
            throw new InvalidOperationException("Initialize the signer before supplying a message.");
        }

        _ec.BlockUpdate(input);
        _rsa.BlockUpdate(input);
        _ml.BlockUpdate(input);
    }

    public byte[] GenerateSignature()
    {
        if (_prefix is null || !_forSigning)
        {
            throw new InvalidOperationException("Initialize with a private key before signing.");
        }

        try
        {
            return [.. _ec.GenerateSignature(), .. _rsa.GenerateSignature(), .. _ml.GenerateSignature()];
        }
        finally
        {
            Reset();
        }
    }

    public bool VerifySignature(byte[] signature)
    {
        if (_prefix is null || _forSigning)
        {
            throw new InvalidOperationException("Initialize with a public key before verification.");
        }

        try
        {
            return signature.Length == SignatureLength
                && _ec.VerifySignature(signature[..EcSignatureSize])
                && _rsa.VerifySignature(signature[EcSignatureSize..(EcSignatureSize + RsaSize)])
                && _ml.VerifySignature(signature[^MlSignatureSize..]);
        }
        catch (Exception error) when (error is ArgumentException or CryptoException or ArithmeticException)
        {
            return false;
        }
        finally
        {
            Reset();
        }
    }

    public static bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message,
        ReadOnlySpan<byte> signature, ReadOnlySpan<byte> domain = default)
    {
        if (publicKey.Length != PublicKeyLength || signature.Length != SignatureLength)
        {
            return false;
        }

        try
        {
            var verifier = new HybridSignature(domain);
            verifier.Init(false, HybridSignatureKeyParameters.FromPublicKey(publicKey));
            verifier.BlockUpdate(message);
            return verifier.VerifySignature(signature.ToArray());
        }
        catch (Exception error) when (error is ArgumentException or CryptoException or ArithmeticException)
        {
            return false;
        }
    }
}

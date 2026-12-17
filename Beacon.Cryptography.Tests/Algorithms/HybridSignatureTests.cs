using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;

using Beacon.Cryptography.Algorithms;
using Beacon.Cryptography.Keys.Signatures;

namespace Beacon.Cryptography.Tests.Algorithms;

public sealed class HybridSignatureTests
{
    private const int CoordinateSize = 48;
    private const int YOffset = 1 + CoordinateSize;
    private const int PointSize = YOffset + CoordinateSize;
    private const int EcSignatureSize = 2 * CoordinateSize;
    private const int ModulusSize = 384;

    [Fact]
    public void Verify_CombinedSignature_RequiresEveryComponent()
    {
        var pair = new HybridSignatureKeyGenerator().GenerateKeyPair();
        var key = ((HybridSignatureKeyParameters)pair.Public).ExportPublicKey();
        ISigner signer = new HybridSignature();
        signer.Init(true, pair.Private);
        signer.BlockUpdate("message"u8);
        var signature = signer.GenerateSignature();
        Assert.Equal(HybridSignature.PublicKeyLength, key.Length);
        Assert.Equal(HybridSignature.SignatureLength, signature.Length);
        using var ec = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP384,
            Q = new ECPoint { X = key[1..YOffset], Y = key[YOffset..PointSize] }
        });
        byte[] prefix = [.. "Beacon/Signature/ECDSA-P384/RSA-PSS-3072/HashML-DSA-65/SHA512\0"u8,
            0, 0, 0, 0, .. key];
        byte[] ecInput = [.. prefix, .. "ECDSA\0message"u8];
        Assert.True(ec.VerifyData(ecInput, signature.AsSpan(0, EcSignatureSize), HashAlgorithmName.SHA512,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = key[PointSize..(PointSize + ModulusSize)], Exponent = [1, 0, 1] });
        byte[] rsaInput = [.. prefix, .. "RSA-PSS\0message"u8];
        Assert.True(rsa.VerifyData(rsaInput, signature.AsSpan(EcSignatureSize, ModulusSize),
            HashAlgorithmName.SHA512, RSASignaturePadding.Pss));
        Assert.True(HybridSignature.Verify(key, "message"u8, signature));
        Assert.False(HybridSignature.Verify(key, "other"u8, signature));
        Assert.False(HybridSignature.Verify(key, "message"u8, signature[..^1]));
        foreach (var index in new[] { 0, EcSignatureSize, EcSignatureSize + ModulusSize })
        {
            var altered = signature.ToArray();
            altered[index] ^= 1;
            Assert.False(HybridSignature.Verify(key, "message"u8, altered));
        }

        key.AsSpan(1, PointSize - 1).Clear();
        Assert.False(HybridSignature.Verify(key, "message"u8, signature));
    }

    [Fact]
    public void Init_WithoutMatchingKey_RejectsSigningAndVerification()
    {
        var pair = new HybridSignatureKeyGenerator().GenerateKeyPair();
        ISigner signer = new HybridSignature();
        Assert.Throws<InvalidOperationException>(() => signer.GenerateSignature());
        Assert.Throws<ArgumentException>(() => signer.Init(false, pair.Private));
        signer.Init(true, pair.Private);
        Assert.Throws<ArgumentException>(() => signer.Init(true, pair.Public));
        Assert.Throws<InvalidOperationException>(() => signer.Update(0));
    }

    [Fact]
    public void VerifySignature_StreamingAndReset_PreserveDomain()
    {
        IAsymmetricCipherKeyPairGenerator generator = new HybridSignatureKeyGenerator();
        var pair = generator.GenerateKeyPair();
        var key = ((HybridSignatureKeyParameters)pair.Public).ExportPublicKey();
        var domain = "orders"u8.ToArray();
        ISigner signer = new HybridSignature(domain);
        domain[0] = 0;
        signer.Init(true, pair.Private);
        signer.Update((byte)'a');
        signer.BlockUpdate("bc"u8.ToArray(), 0, 2);
        var signature = signer.GenerateSignature();
        Assert.True(HybridSignature.Verify(key, "abc"u8, signature, "orders"u8));
        Assert.False(HybridSignature.Verify(key, "abc"u8, signature));
        Assert.False(HybridSignature.Verify(key, "abc"u8, signature, "orders\0"u8));
        Assert.False(HybridSignature.Verify(key, "sabc"u8, signature, "order"u8));

        var empty = signer.GenerateSignature();
        signer.Init(false, HybridSignatureKeyParameters.FromPublicKey(key));
        signer.BlockUpdate("wrong"u8);
        Assert.False(signer.VerifySignature(signature));
        signer.BlockUpdate("abc"u8);
        Assert.True(signer.VerifySignature(signature));
        Assert.True(signer.VerifySignature(empty));
    }

    [Fact]
    public void Verify_MatchingComponentsFromDifferentKeySets_RejectsSplice()
    {
        var generator = new HybridSignatureKeyGenerator();
        var first = generator.GenerateKeyPair();
        var second = generator.GenerateKeyPair();
        var signer = new HybridSignature();
        signer.Init(true, first.Private);
        var signature = signer.GenerateSignature();
        signer.Init(true, second.Private);
        var replacement = signer.GenerateSignature();
        var key = ((HybridSignatureKeyParameters)first.Public).ExportPublicKey();
        var other = ((HybridSignatureKeyParameters)second.Public).ExportPublicKey();
        other.AsSpan(0, PointSize).CopyTo(key);
        replacement.AsSpan(0, EcSignatureSize).CopyTo(signature);
        Assert.False(HybridSignature.Verify(key, [], signature));
    }
}

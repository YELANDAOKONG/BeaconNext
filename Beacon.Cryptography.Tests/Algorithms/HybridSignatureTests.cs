using System.Security.Cryptography;

using Beacon.Cryptography.Algorithms;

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
        var signer = new HybridSignature();
        var key = signer.ExportPublicKey();
        var signature = signer.Sign("message"u8);
        Assert.Equal(HybridSignature.PublicKeyLength, key.Length);
        Assert.Equal(HybridSignature.SignatureLength, signature.Length);
        using var ec = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP384,
            Q = new ECPoint { X = key[1..YOffset], Y = key[YOffset..PointSize] }
        });
        Assert.True(ec.VerifyData("message"u8, signature.AsSpan(0, EcSignatureSize), HashAlgorithmName.SHA512,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = key[PointSize..(PointSize + ModulusSize)], Exponent = [1, 0, 1] });
        Assert.True(rsa.VerifyData("message"u8, signature.AsSpan(EcSignatureSize, ModulusSize),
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
}

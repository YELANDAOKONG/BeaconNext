using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;

namespace Beacon.Cryptography.Keys.Signatures;

public sealed class HybridSignatureKeyParameters : AsymmetricKeyParameter
{
    internal const int RsaSize = 3072 / 8;
    private const int MlPublicSize = 1952;
    private const int PublicExponent = 65537;
    public const int PublicKeyLength = P384KeyEncoding.PublicKeySize + RsaSize + MlPublicSize;

    internal static BigInteger Exponent { get; } = BigInteger.ValueOf(PublicExponent);
    internal static MLDsaParameters MlParameters => MLDsaParameters.ml_dsa_65_with_sha512;

    internal AsymmetricKeyParameter Ec { get; }
    internal AsymmetricKeyParameter Rsa { get; }
    internal AsymmetricKeyParameter Ml { get; }
    private readonly byte[] _publicKey;

    internal HybridSignatureKeyParameters(AsymmetricKeyParameter ec, AsymmetricKeyParameter rsa,
        AsymmetricKeyParameter ml, byte[] publicKey) : base(ec.IsPrivate)
    {
        Ec = ec;
        Rsa = rsa;
        Ml = ml;
        _publicKey = publicKey;
    }

    public byte[] ExportPublicKey() => _publicKey.ToArray();

    public static HybridSignatureKeyParameters FromPublicKey(ReadOnlySpan<byte> publicKey)
    {
        if (publicKey.Length != PublicKeyLength)
        {
            throw new ArgumentException("Invalid signature public key length.", nameof(publicKey));
        }

        var encoded = publicKey.ToArray();
        var ec = P384KeyEncoding.DecodePublicKey(encoded.AsSpan(0, P384KeyEncoding.PublicKeySize));
        var modulus = new BigInteger(1, encoded, P384KeyEncoding.PublicKeySize, RsaSize);
        if (modulus.BitLength != RsaSize * 8)
        {
            throw new ArgumentException("Invalid RSA modulus length.", nameof(publicKey));
        }

        var rsa = new RsaKeyParameters(false, modulus, Exponent);
        var ml = MLDsaPublicKeyParameters.FromEncoding(MlParameters, encoded[^MlPublicSize..]);
        return new HybridSignatureKeyParameters(ec, rsa, ml, encoded);
    }

    public override bool Equals(object? obj) =>
        obj is HybridSignatureKeyParameters other && IsPrivate == other.IsPrivate
        && _publicKey.AsSpan().SequenceEqual(other._publicKey);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(IsPrivate);
        hash.AddBytes(_publicKey);
        return hash.ToHashCode();
    }
}

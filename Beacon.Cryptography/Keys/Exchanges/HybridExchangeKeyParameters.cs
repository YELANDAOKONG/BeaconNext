using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Utilities;

namespace Beacon.Cryptography.Keys.Exchanges;

public sealed class HybridExchangeKeyParameters : AsymmetricKeyParameter
{
    internal const int DhSize = 3072 / 8;
    internal const int ClassicalSize = P384KeyEncoding.PublicKeySize + DhSize;
    private const int MlPublicSize = 1184;
    public const int PublicKeyLength = ClassicalSize + MlPublicSize;
    internal static DHParameters Group => DHStandardGroups.rfc7919_ffdhe3072;
    internal static MLKemParameters MlParameters => MLKemParameters.ml_kem_768;

    internal AsymmetricKeyParameter Ec { get; }
    internal AsymmetricKeyParameter Dh { get; }
    internal AsymmetricKeyParameter Ml { get; }
    private readonly byte[] _publicKey;
    private int _used;

    internal HybridExchangeKeyParameters(AsymmetricKeyParameter ec, AsymmetricKeyParameter dh,
        AsymmetricKeyParameter ml, byte[] publicKey) : base(ec.IsPrivate)
    {
        Ec = ec;
        Dh = dh;
        Ml = ml;
        _publicKey = publicKey;
    }

    public byte[] ExportPublicKey() => _publicKey.ToArray();

    public static HybridExchangeKeyParameters FromPublicKey(ReadOnlySpan<byte> publicKey)
    {
        if (publicKey.Length != PublicKeyLength)
        {
            throw new ArgumentException("Invalid exchange public key length.", nameof(publicKey));
        }

        var encoded = publicKey.ToArray();
        var (ec, dh) = DecodeClassical(encoded);
        var ml = MLKemPublicKeyParameters.FromEncoding(MlParameters, encoded[ClassicalSize..]);
        return new HybridExchangeKeyParameters(ec, dh, ml, encoded);
    }

    internal static (ECPublicKeyParameters Ec, DHPublicKeyParameters Dh) DecodeClassical(byte[] encoded)
    {
        var ec = P384KeyEncoding.DecodePublicKey(encoded.AsSpan(0, P384KeyEncoding.PublicKeySize));
        var y = new BigInteger(1, encoded, P384KeyEncoding.PublicKeySize, DhSize);
        return (ec, new DHPublicKeyParameters(y, Group));
    }

    internal static byte[] EncodeClassical(AsymmetricKeyParameter ec, AsymmetricKeyParameter dh) =>
        [.. P384KeyEncoding.EncodePublicKey((ECPublicKeyParameters)ec),
            .. BigIntegers.AsUnsignedByteArray(DhSize, ((DHPublicKeyParameters)dh).Y)];

    internal void Consume()
    {
        if (!IsPrivate || Interlocked.Exchange(ref _used, 1) != 0)
        {
            throw new InvalidOperationException("An unused exchange private key is required.");
        }
    }

    public override bool Equals(object? obj) =>
        obj is HybridExchangeKeyParameters other && IsPrivate == other.IsPrivate
        && _publicKey.AsSpan().SequenceEqual(other._publicKey);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(IsPrivate);
        hash.AddBytes(_publicKey);
        return hash.ToHashCode();
    }
}

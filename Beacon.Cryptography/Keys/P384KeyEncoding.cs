using System.Security.Cryptography;

using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Crypto.Parameters;

namespace Beacon.Cryptography.Keys;

internal static class P384KeyEncoding
{
    public const int FieldSize = 48;
    public const int PublicKeySize = 1 + 2 * FieldSize;
    public const int MaxPrivateKeySize = EcKeyEncoding.MaxPrivateKeySize;

    private static readonly ECDomainParameters _domain =
        new(SecNamedCurves.GetByOid(SecObjectIdentifiers.SecP384r1));

    public static ECCurve Curve => ECCurve.NamedCurves.nistP384;

    public static bool IsExpectedCurve(ECCurve curve) => EcKeyEncoding.IsExpectedCurve(curve, Curve);

    public static void Encode(ECPoint point, Span<byte> destination) =>
        EcKeyEncoding.Encode(point, destination, FieldSize);

    public static ECParameters Decode(ReadOnlySpan<byte> source) =>
        EcKeyEncoding.Decode(source, Curve, FieldSize);

    internal static byte[] EncodePublicKey(ECPublicKeyParameters key)
    {
        if (!_domain.Equals(key.Parameters))
        {
            throw new ArgumentException("Expected a P-384 key.", nameof(key));
        }

        return key.Q.GetEncoded(false);
    }

    internal static ECPublicKeyParameters DecodePublicKey(ReadOnlySpan<byte> encoded)
    {
        if (!EcKeyEncoding.IsUncompressedPoint(encoded, FieldSize))
        {
            throw new ArgumentException("Invalid P-384 point.", nameof(encoded));
        }

        return new ECPublicKeyParameters(_domain.Curve.DecodePoint(encoded.ToArray()), _domain);
    }
}

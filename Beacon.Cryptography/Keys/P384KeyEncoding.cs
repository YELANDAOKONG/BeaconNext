using System.Security.Cryptography;

namespace Beacon.Cryptography.Keys;

internal static class P384KeyEncoding
{
    public const int FieldSize = 48;
    public const int PublicKeySize = 1 + 2 * FieldSize;
    public const int MaxPrivateKeySize = EcKeyEncoding.MaxPrivateKeySize;

    public static ECCurve Curve => ECCurve.NamedCurves.nistP384;

    public static bool IsExpectedCurve(ECCurve curve) => EcKeyEncoding.IsExpectedCurve(curve, Curve);

    public static void Encode(ECPoint point, Span<byte> destination) =>
        EcKeyEncoding.Encode(point, destination, FieldSize);

    public static ECParameters Decode(ReadOnlySpan<byte> source) =>
        EcKeyEncoding.Decode(source, Curve, FieldSize);
}

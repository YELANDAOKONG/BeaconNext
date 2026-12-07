using System.Security.Cryptography;

namespace Beacon.Cryptography.Keys;

internal static class P521KeyEncoding
{
    public const int FieldSize = 66;
    public const int PublicKeySize = 1 + 2 * FieldSize;
    public const int MaxPrivateKeySize = EcKeyEncoding.MaxPrivateKeySize;

    // A 521-bit coordinate uses only one bit in the first of its 66 bytes.
    private const byte MaxFirstCoordinateByte = 0x01;

    public static ECCurve Curve => ECCurve.NamedCurves.nistP521;

    public static bool IsExpectedCurve(ECCurve curve) => EcKeyEncoding.IsExpectedCurve(curve, Curve);

    public static void Encode(ECPoint point, Span<byte> destination) =>
        EcKeyEncoding.Encode(point, destination, FieldSize, MaxFirstCoordinateByte);

    public static ECParameters Decode(ReadOnlySpan<byte> source) =>
        EcKeyEncoding.Decode(source, Curve, FieldSize, MaxFirstCoordinateByte);
}

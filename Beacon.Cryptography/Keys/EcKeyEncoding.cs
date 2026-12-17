using System.Security.Cryptography;

namespace Beacon.Cryptography.Keys;

internal static class EcKeyEncoding
{
    public const int MaxPrivateKeySize = 512;

    private const byte UncompressedPoint = 0x04;

    public static bool IsExpectedCurve(ECCurve curve, ECCurve expected) =>
        curve.IsNamed && curve.Oid.Value == expected.Oid.Value;

    public static void Encode(
        ECPoint point, Span<byte> destination, int fieldSize, byte maxFirstCoordinateByte = byte.MaxValue)
    {
        if (destination.Length < 1 + 2 * fieldSize)
        {
            throw new ArgumentException("Destination is too short for the uncompressed EC point.", nameof(destination));
        }

        var x = point.X.AsSpan();
        var y = point.Y.AsSpan();
        if (x.Length != fieldSize || y.Length != fieldSize
            || x[0] > maxFirstCoordinateByte || y[0] > maxFirstCoordinateByte)
        {
            throw new CryptographicException("Invalid EC coordinate encoding.");
        }

        destination[0] = UncompressedPoint;
        x.CopyTo(destination.Slice(1, fieldSize));
        y.CopyTo(destination.Slice(1 + fieldSize, fieldSize));
    }

    internal static bool IsUncompressedPoint(ReadOnlySpan<byte> source, int fieldSize) =>
        source.Length == 1 + 2 * fieldSize && source[0] == UncompressedPoint;

    // Parses the SEC 1 representation. The cryptographic provider validates the point on import.
    public static ECParameters Decode(
        ReadOnlySpan<byte> source, ECCurve curve, int fieldSize, byte maxFirstCoordinateByte = byte.MaxValue)
    {
        if (!IsUncompressedPoint(source, fieldSize))
        {
            throw new CryptographicException("Invalid uncompressed EC point encoding.");
        }

        var x = source.Slice(1, fieldSize);
        var y = source.Slice(1 + fieldSize, fieldSize);
        if (x[0] > maxFirstCoordinateByte || y[0] > maxFirstCoordinateByte)
        {
            throw new CryptographicException("Invalid EC coordinate encoding.");
        }

        return new ECParameters
        {
            Curve = curve,
            Q = new ECPoint { X = x.ToArray(), Y = y.ToArray() }
        };
    }
}

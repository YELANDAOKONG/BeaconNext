using System.Buffers.Binary;

namespace Beacon.Cryptography.Algorithms;

internal static class HybridDomain
{
    // Suite labels are fixed ASCII literals. The application domain is arbitrary binary data.
    internal static byte[] CreatePrefix(ReadOnlySpan<byte> suite, ReadOnlySpan<byte> domain,
        ReadOnlySpan<byte> publicKey)
    {
        Span<byte> length = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(length, domain.Length);
        return [.. suite, 0, .. length, .. domain, .. publicKey];
    }
}

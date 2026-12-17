using System.Security.Cryptography;

using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

using Beacon.Cryptography.Keys;

namespace Beacon.Cryptography.Tests.Keys;

public sealed class P384KeyGeneratorTests
{
    [Fact]
    public void Generate_FreshKeyPair_MatchesExpectedCurveAndPublicPoint()
    {
        var pair = P384KeyGenerator.Generate(new SecureRandom());
        var secret = Assert.IsType<ECPrivateKeyParameters>(pair.Private);
        var key = Assert.IsType<ECPublicKeyParameters>(pair.Public);
        Assert.Equal(ECCurve.NamedCurves.nistP384.Oid.Value, key.PublicKeyParamSet.Id);
        Assert.True(key.Parameters.G.Multiply(secret.D).Equals(key.Q));
        Assert.Equal(P384KeyEncoding.PublicKeySize, key.Q.GetEncoded(false).Length);
    }
}

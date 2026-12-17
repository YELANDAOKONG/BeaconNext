using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace Beacon.Cryptography.Keys;

internal static class P521KeyGenerator
{
    internal static AsymmetricCipherKeyPair Generate(SecureRandom random)
    {
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(SecObjectIdentifiers.SecP521r1, random));
        return generator.GenerateKeyPair();
    }
}

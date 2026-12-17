using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;

using Beacon.Cryptography.Keys.Signatures;

namespace Beacon.Cryptography.Tests.Keys.Signatures;

public sealed class HybridSignatureKeyGeneratorTests
{
    [Fact]
    public void GenerateKeyPair_ExplicitInitialization_ExportsOnlyPublicMaterial()
    {
        IAsymmetricCipherKeyPairGenerator generator = new HybridSignatureKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridSignatureKeyGenerator.RsaBits));
        var pair = generator.GenerateKeyPair();
        var privateKey = Assert.IsType<HybridSignatureKeyParameters>(pair.Private);
        var publicKey = Assert.IsType<HybridSignatureKeyParameters>(pair.Public);
        var encoded = privateKey.ExportPublicKey();
        var imported = HybridSignatureKeyParameters.FromPublicKey(encoded);
        Array.Clear(encoded);
        Assert.False(imported.IsPrivate);
        Assert.Equal(publicKey, imported);
        Assert.Equal(publicKey.ExportPublicKey(), imported.ExportPublicKey());
    }
}

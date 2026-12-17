using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace Beacon.Cryptography.Keys.Exchanges;

public sealed class HybridExchangeKeyGenerator : IAsymmetricCipherKeyPairGenerator
{
    public const int DhBits = HybridExchangeKeyParameters.DhSize * 8;
    private SecureRandom _random = new();

    public void Init(KeyGenerationParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Strength != DhBits)
        {
            throw new ArgumentException("This suite requires FFDHE-3072.", nameof(parameters));
        }

        _random = parameters.Random;
    }

    public AsymmetricCipherKeyPair GenerateKeyPair()
    {
        var ec = P384KeyGenerator.Generate(_random);
        var dh = GenerateDh(_random);
        var generator = new MLKemKeyPairGenerator();
        generator.Init(new MLKemKeyGenerationParameters(_random, HybridExchangeKeyParameters.MlParameters));
        var ml = generator.GenerateKeyPair();
        byte[] encoded = [.. HybridExchangeKeyParameters.EncodeClassical(ec.Public, dh.Public),
            .. ((MLKemPublicKeyParameters)ml.Public).GetEncoded()];
        return new AsymmetricCipherKeyPair(
            new HybridExchangeKeyParameters(ec.Public, dh.Public, ml.Public, encoded),
            new HybridExchangeKeyParameters(ec.Private, dh.Private, ml.Private, encoded));
    }

    internal static AsymmetricCipherKeyPair GenerateDh(SecureRandom random)
    {
        var generator = new DHKeyPairGenerator();
        generator.Init(new DHKeyGenerationParameters(random, HybridExchangeKeyParameters.Group));
        return generator.GenerateKeyPair();
    }
}

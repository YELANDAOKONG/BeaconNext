using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace Beacon.Cryptography.Keys.Signatures;

public sealed class HybridSignatureKeyGenerator : IAsymmetricCipherKeyPairGenerator
{
    private const int PrimeCertainty = 128;
    public const int RsaBits = HybridSignatureKeyParameters.RsaSize * 8;
    private SecureRandom _random = new();

    public void Init(KeyGenerationParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Strength != RsaBits)
        {
            throw new ArgumentException("This suite requires RSA-3072.", nameof(parameters));
        }

        _random = parameters.Random;
    }

    public AsymmetricCipherKeyPair GenerateKeyPair()
    {
        var ec = P384KeyGenerator.Generate(_random);
        var rsaGenerator = new RsaKeyPairGenerator();
        rsaGenerator.Init(new RsaKeyGenerationParameters(
            HybridSignatureKeyParameters.Exponent, _random, RsaBits, PrimeCertainty));
        var rsa = rsaGenerator.GenerateKeyPair();
        var mlGenerator = new MLDsaKeyPairGenerator();
        mlGenerator.Init(new MLDsaKeyGenerationParameters(_random, HybridSignatureKeyParameters.MlParameters));
        var ml = mlGenerator.GenerateKeyPair();

        byte[] encoded = [.. P384KeyEncoding.EncodePublicKey((ECPublicKeyParameters)ec.Public),
            .. ((RsaKeyParameters)rsa.Public).Modulus.ToByteArrayUnsigned(),
            .. ((MLDsaPublicKeyParameters)ml.Public).GetEncoded()];
        return new AsymmetricCipherKeyPair(
            new HybridSignatureKeyParameters(ec.Public, rsa.Public, ml.Public, encoded),
            new HybridSignatureKeyParameters(ec.Private, rsa.Private, ml.Private, encoded));
    }
}

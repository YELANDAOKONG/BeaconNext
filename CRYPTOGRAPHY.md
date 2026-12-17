# Beacon Cryptography implementation

`Beacon.Cryptography` owns the following Beacon-specific compositions over
BouncyCastle. The `Algorithms` namespace owns composition and framing.
The `Keys` namespace owns P-256, P-384 and P-521 key generation and point
encoding. `Keys.Signatures` owns the hybrid signature key generator and key
parameters. `Keys.Exchanges` owns the exchange key generator and key
parameters. Signing and key exchange both use P-384 with independent keys.
Algorithm instances are stateful and must not be shared concurrently.

All sizes below are bytes. Integers are unsigned, fixed-width
and big-endian. P-384 points use uncompressed SEC 1 encoding (97 bytes).
SHA-512 is used for configurable message hashes and HKDF. Standard internal
functions of ML-DSA, ML-KEM and both AEAD modes remain unchanged.

- `LayeredEncryption` takes 64 random or derived bytes. The first 32 key
  AES-256-GCM and the last 32 key Twofish-256-EAX. The outer plaintext is
  the random EAX nonce (16), EAX ciphertext and EAX tag (16). The wire
  format is the random GCM nonce (12), GCM ciphertext and GCM tag (16).
  Both layers authenticate the same caller-supplied associated data.
  The static one-shot methods and the `IAeadCipher` interface share the
  same format. Initialize with a 64-byte `KeyParameter`. Encryption
  generates both nonces internally. Supply AAD separately for each
  message. Updates buffer the whole message and return zero. Bound message
  sizes before buffering. Only `DoFinal` releases output and it clears
  buffered input and AAD after processing. `GetMac` returns the outer tag.
  Dispose the cipher to clear its key copy.
  Rotate keys well before 2^32 encryptions per key across all senders.
- `HybridSignatureKeyGenerator` implements BouncyCastle's
  `IAsymmetricCipherKeyPairGenerator`. Call `GenerateKeyPair()` explicitly.
  The generator defaults to a secure random source. Optional `Init` takes
  a random source and a fixed RSA strength of 3072 bits.
  `HybridSignature` implements `ISigner` and takes an optional application
  domain at construction. Call `Init(true, pair.Private)` to sign or
  `Init(false, pair.Public)` to verify. Use `Update` or `BlockUpdate` to
  stream the message. Finalization and reset restore the domain framing.
  Use `HybridSignatureKeyParameters.ExportPublicKey()` and `FromPublicKey`
  for public key transport. Private keys remain in memory.
  The public key concatenates P-384, the RSA-3072 modulus (384, fixed
  exponent 65537) and the ML-DSA-65 public key (1952). All three signatures
  cover the same message and must verify. Order is deterministic ECDSA
  with SHA-512 (96, P1363), RSA-PSS with SHA-512, MGF1-SHA-512 and 64-byte
  salt (384), then HashML-DSA-65 with SHA-512 and empty context (3309).
  Authenticate the complete public key as a unit.
- `HybridExchangeKeyGenerator` implements `IAsymmetricCipherKeyPairGenerator`.
  Generate a fresh recipient pair explicitly with `GenerateKeyPair()`.
  Use `HybridExchangeKeyParameters.ExportPublicKey()` and `FromPublicKey`
  for transport. Construct `HybridExchange` with the optional domain.
  Initialize through `IKemEncapsulator.Init(pair.Public)` on the sender
  and `IKemDecapsulator.Init(pair.Private)` on the recipient. Supply
  buffers of exactly `EncapsulationLength` and `SecretLength` bytes.
  The recipient publishes P-384, RFC 7919
  ffdhe3072 (384) and ML-KEM-768 (1184) public keys in that order.
  Encapsulation returns the sender's fresh P-384 and ffdhe3072 public
  keys followed by the ML-KEM ciphertext (1088). Decapsulation consumes
  the private key across all instances and domains once both lengths pass validation,
  even if subsequent cryptographic processing fails.
  HKDF-SHA-512 with absent salt takes the ECDH x coordinate (48), DH
  secret (384) and ML-KEM secret (32) concatenated in order. Its info
  concatenates the exchange prefix below, the complete encapsulation and
  either ASCII `AES-256-GCM` or `Twofish-256-EAX`. Derive 32 bytes per
  label and concatenate the two outputs in that order.
  Callers must authenticate the exchange transcript and peer identities,
  confirm key agreement before relying on it, and clear shared key buffers
  after use. Modified ML-KEM ciphertext can yield a different shared key
  without an exception. Discard the instance after use.

## Domain separation

Both operations prefix their inputs with the ASCII suite label, one zero
byte, a four-byte big-endian domain length, the exact application domain
bytes and the complete fixed-width public key (recipient for exchange).
The default domain is empty. Applications sharing keys across purposes
must select distinct, locally agreed domains for each purpose and role.
Never accept the expected domain solely from the peer.

- Signing uses `Beacon/Signature/ECDSA-P384/RSA-PSS-3072/HashML-DSA-65/SHA512`.
  Each component signs the prefix, its ASCII label (`ECDSA`, `RSA-PSS`
  or `HashML-DSA`), one zero byte and the message.
- Exchange uses `Beacon/Exchange/ECDHE-P384/FFDHE3072/ML-KEM-768/HKDF-SHA512`.
  Different domains yield different keys. Confirm the key before use.

Earlier unframed signatures must be reissued. Upgrade exchange peers
together and establish fresh keys. There is no legacy fallback.

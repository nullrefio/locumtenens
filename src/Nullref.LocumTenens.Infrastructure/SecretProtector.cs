using System.Security.Cryptography;
using System.Text;

namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// Encrypts a secret that has to be stored and read back later (the HireHub API token), as opposed
/// to <see cref="PasswordHasher"/>, which is one-way.
/// </summary>
public interface ISecretProtector
{
    /// <summary>Encrypts <paramref name="plainText"/>; the result is base64 and different on every call.</summary>
    string Protect(string plainText);

    /// <summary>
    /// The original text, or <c>null</c> when <paramref name="protectedValue"/> was not produced by
    /// this key (a rotated signing key, a damaged value). Never throws on bad input: the caller
    /// treats it as "nothing stored" and asks the admin to enter the secret again.
    /// </summary>
    string? Unprotect(string protectedValue);
}

/// <summary>
/// AES-256-GCM with a key derived (HKDF-SHA256) from the JWT signing key. That key is already a
/// required, persistent deployment secret, which is the point: ASP.NET Core Data Protection would
/// need its key ring persisted to a volume, and in a container that is rebuilt on every deploy a
/// forgotten volume silently makes every stored secret unreadable. The trade is that rotating
/// <c>Jwt:SigningKey</c> also invalidates stored secrets — they have to be entered again.
/// </summary>
/// <remarks>
/// Format: <c>base64( version(1) | nonce(12) | tag(16) | ciphertext )</c>. The version byte leaves
/// room to change the scheme without guessing at old values.
/// </remarks>
public sealed class SecretProtector : ISecretProtector
{
    private const byte Version = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private static readonly byte[] s_info = Encoding.UTF8.GetBytes("Nullref.LocumTenens.SecretProtector.v1");

    private readonly byte[] _key;

    public SecretProtector(string signingKey)
    {
        if (string.IsNullOrWhiteSpace(signingKey))
            throw new ArgumentException("A signing key is required to protect secrets.", nameof(signingKey));

        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(signingKey), 32, salt: null, info: s_info);
    }

    public string Protect(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);

        var plain = Encoding.UTF8.GetBytes(plainText);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var cipher = new byte[plain.Length];

        using (var aes = new AesGcm(_key, TagSize))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }

        var result = new byte[1 + NonceSize + TagSize + cipher.Length];
        result[0] = Version;
        nonce.CopyTo(result, 1);
        tag.CopyTo(result, 1 + NonceSize);
        cipher.CopyTo(result, 1 + NonceSize + TagSize);
        return Convert.ToBase64String(result);
    }

    public string? Unprotect(string protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue)) return null;

        try
        {
            var data = Convert.FromBase64String(protectedValue);
            if (data.Length < 1 + NonceSize + TagSize || data[0] != Version) return null;

            var nonce = data.AsSpan(1, NonceSize);
            var tag = data.AsSpan(1 + NonceSize, TagSize);
            var cipher = data.AsSpan(1 + NonceSize + TagSize);
            var plain = new byte[cipher.Length];

            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            return null;
        }
    }
}

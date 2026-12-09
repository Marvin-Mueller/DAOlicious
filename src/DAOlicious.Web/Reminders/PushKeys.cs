using System.Security.Cryptography;

namespace DAOlicious.Web.Reminders;

/// <summary>
/// The app's VAPID key pair (RFC 8292) for web push, from the Fly secret
/// <c>VAPID_PRIVATE_KEY</c> (base64 PKCS#8 as <c>openssl pkcs8 -topk8</c> writes it, or the raw
/// 32-byte private value in base64url). The public key is derived from it, so there is one
/// secret only. Without the secret reminders are not offered (<see cref="IsConfigured"/>).
/// </summary>
public sealed class PushKeys : IDisposable
{
    /// <summary>Configuration key (environment variable) of the private key.</summary>
    public const string ConfigKey = "VAPID_PRIVATE_KEY";

    private readonly ECDsa? _key;

    /// <summary>Reads the key; a malformed value counts as not configured and is logged once by the caller.</summary>
    public PushKeys(string? privateKey)
    {
        _key = Import(privateKey);
        PublicKey = _key is null ? null : PushBase64.Encode(PublicKeyBytes(_key));
    }

    /// <summary>True when a valid key pair is configured.</summary>
    public bool IsConfigured => _key is not null;

    /// <summary>True when a value was given but could not be read.</summary>
    public bool IsMalformed { get; private init; }

    /// <summary>The public key, uncompressed point in base64url (the browser's <c>applicationServerKey</c>), or null.</summary>
    public string? PublicKey { get; }

    /// <summary>The private key for signing; throws when none is configured.</summary>
    internal ECDsa Key => _key ?? throw new InvalidOperationException("No VAPID key configured.");

    /// <summary>Builds the keys from configuration.</summary>
    public static PushKeys From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var value = configuration[ConfigKey];
        var keys = new PushKeys(value);
        return keys.IsConfigured || string.IsNullOrWhiteSpace(value) ? keys : new PushKeys(null) { IsMalformed = true };
    }

    /// <summary>The uncompressed public point 0x04 || X || Y of a P-256 key.</summary>
    internal static byte[] PublicKeyBytes(ECDsa key)
    {
        var p = key.ExportParameters(false);
        return [0x04, .. p.Q.X!, .. p.Q.Y!];
    }

    private static ECDsa? Import(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var bytes = PushBase64.TryDecode(value.Trim());
        if (bytes is null)
        {
            return null;
        }

        var key = ECDsa.Create();
        try
        {
            if (bytes.Length == 32)
            {
                key.ImportParameters(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = bytes });
            }
            else
            {
                key.ImportPkcs8PrivateKey(bytes, out _);
            }

            if (key.KeySize != 256)
            {
                key.Dispose();
                return null;
            }

            return key;
        }
        catch (CryptographicException)
        {
            key.Dispose();
            return null;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _key?.Dispose();
}

/// <summary>Base64url without padding (RFC 4648 §5), as web push uses it; also reads plain base64.</summary>
public static class PushBase64
{
    /// <summary>Encodes without padding.</summary>
    public static string Encode(ReadOnlySpan<byte> bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);

    /// <summary>The bytes of a base64url or base64 text, or null when it is neither.</summary>
    public static byte[]? TryDecode(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var normal = text.Replace('-', '+').Replace('_', '/').TrimEnd('=');
        normal = normal.PadRight(normal.Length + ((4 - (normal.Length % 4)) % 4), '=');
        try
        {
            return Convert.FromBase64String(normal);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

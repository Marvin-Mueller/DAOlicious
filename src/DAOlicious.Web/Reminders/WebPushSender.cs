using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DAOlicious.Web.Reminders;

/// <summary>
/// Sends one web push message (RFC 8030) with an end-to-end encrypted payload (RFC 8291,
/// <c>aes128gcm</c>) and VAPID authentication (RFC 8292), with the BCL's cryptography only
/// (ADR 0049). The push service sees that a message was sent, never its content. Errors are
/// logged without endpoint or content.
/// </summary>
public sealed partial class WebPushSender(IHttpClientFactory clients, PushKeys keys, TimeProvider time, ILogger<WebPushSender> log)
{
    /// <summary>Name of the HTTP client (with its timeout).</summary>
    public const string ClientName = "web-push";

    /// <summary>How long a push service keeps an undelivered message: the reminder is about today.</summary>
    private const int TimeToLiveSeconds = 6 * 60 * 60;

    /// <summary>Record size of the single record (RFC 8188); payloads stay far below it.</summary>
    private const int RecordSize = 4096;

    /// <summary>Sends <paramref name="message"/> to the device; the outcome says whether to keep the subscription.</summary>
    /// <param name="device">The device's endpoint and keys.</param>
    /// <param name="message">What the service worker shows.</param>
    /// <param name="subject">The VAPID contact (the app's https origin).</param>
    /// <param name="ct">Cancellation.</param>
    public async Task<PushOutcome> SendAsync(PushEndpoint device, PushMessage message, string subject, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(message);
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(message, PushMessage.Json);
            var body = Encrypt(payload, PushBase64.TryDecode(device.P256dh)!, PushBase64.TryDecode(device.Auth)!);
            var endpoint = new Uri(device.Url);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            request.Content.Headers.ContentEncoding.Add("aes128gcm");
            request.Headers.Add("TTL", TimeToLiveSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            request.Headers.Add("Urgency", "normal");
            _ = request.Headers.TryAddWithoutValidation(
                "Authorization", $"vapid t={VapidToken(endpoint, subject, time.GetUtcNow())}, k={keys.PublicKey}");
            using var response = await clients.CreateClient(ClientName).SendAsync(request, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return PushOutcome.Sent;
            }

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return PushOutcome.Gone;
            }

            LogRefused(log, (int)response.StatusCode);
            return PushOutcome.Failed;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or CryptographicException)
        {
            LogFailed(log, e.GetType().Name);
            return PushOutcome.Failed;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push service answered {Status} for a reminder")]
    private static partial void LogRefused(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending a reminder failed: {Error}")]
    private static partial void LogFailed(ILogger logger, string error);

    /// <summary>The signed VAPID JWT for the endpoint's origin, valid for 12 hours (RFC 8292 §2).</summary>
    internal string VapidToken(Uri endpoint, string subject, DateTimeOffset now)
    {
        var header = PushBase64.Encode("""{"typ":"JWT","alg":"ES256"}"""u8);
        var claims = PushBase64.Encode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = endpoint.GetLeftPart(UriPartial.Authority),
            ["exp"] = now.AddHours(12).ToUnixTimeSeconds(),
            ["sub"] = subject,
        }));
        var signed = $"{header}.{claims}";
        var signature = keys.Key.SignData(Encoding.ASCII.GetBytes(signed), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{signed}.{PushBase64.Encode(signature)}";
    }

    /// <summary>Encrypts with a fresh key pair and salt (RFC 8291 §3).</summary>
    internal static byte[] Encrypt(byte[] plaintext, byte[] devicePublicKey, byte[] authSecret)
    {
        using var own = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(plaintext, devicePublicKey, authSecret, own, RandomNumberGenerator.GetBytes(16));
    }

    /// <summary>Encrypts with the given key pair and salt: the RFC 8291 example checks this.</summary>
    internal static byte[] Encrypt(byte[] plaintext, byte[] devicePublicKey, byte[] authSecret, ECDiffieHellman own, byte[] salt)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentNullException.ThrowIfNull(devicePublicKey);
        ArgumentNullException.ThrowIfNull(authSecret);
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(salt);
        if (devicePublicKey.Length != 65 || devicePublicKey[0] != 0x04)
        {
            throw new CryptographicException("Device key is not an uncompressed P-256 point.");
        }

        using var device = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = devicePublicKey[1..33], Y = devicePublicKey[33..] },
        });
        var p = own.ExportParameters(false);
        byte[] ownPublic = [0x04, .. p.Q.X!, .. p.Q.Y!];
        var shared = own.DeriveRawSecretAgreement(device.PublicKey);

        // IKM = HKDF(auth_secret, ecdh_secret, "WebPush: info" || 0x00 || ua_public || as_public, 32)
        byte[] keyInfo = [.. "WebPush: info"u8, 0x00, .. devicePublicKey, .. ownPublic];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, authSecret, keyInfo);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, [.. "Content-Encoding: aes128gcm"u8, 0x00]);
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, [.. "Content-Encoding: nonce"u8, 0x00]);

        // One record: the plaintext and the last-record delimiter 0x02, no padding.
        byte[] padded = [.. plaintext, 0x02];
        var cipher = new byte[padded.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(cek, 16))
        {
            aes.Encrypt(nonce, padded, cipher, tag);
        }

        var header = new byte[16 + 4 + 1];
        salt.CopyTo(header, 0);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(16), RecordSize);
        header[20] = (byte)ownPublic.Length;
        return [.. header, .. ownPublic, .. cipher, .. tag];
    }
}

/// <summary>What a push did.</summary>
public enum PushOutcome
{
    /// <summary>The push service took it.</summary>
    Sent = 0,

    /// <summary>The device is no longer subscribed (404/410): forget the subscription.</summary>
    Gone = 1,

    /// <summary>Anything else: try again on the next wake-up.</summary>
    Failed = 2,
}

/// <summary>The payload the service worker turns into a notification (<c>wwwroot/sw.js</c>, "push").</summary>
/// <param name="Title">Notification title.</param>
/// <param name="Body">The lines, one per row.</param>
/// <param name="Url">Same-origin path a tap opens.</param>
/// <param name="Tag">Replaces an earlier reminder still on screen.</param>
public sealed record PushMessage(string Title, string Body, string Url, string Tag = "dao-reminder")
{
    /// <summary>camelCase, as the service worker reads it.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
}

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DAOlicious.Web.Reminders;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>Web push without a library (ADR 0049): RFC 8291 encryption and RFC 8292 VAPID.</summary>
public sealed class WebPushSenderTests
{
    /// <summary>RFC 8291, section 5 ("Push Message Encryption Example").</summary>
    private const string Plaintext = "When I grow up, I want to be a watermelon";
    private const string SenderPrivate = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
    private const string SenderPublic = "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string DevicePrivate = "q1dXpw3UpT5VOmu_cf_v6ih07Aems3njxI-JWgLcM94";
    private const string DevicePublic = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Salt = "DGv6ra1nlYgDCS1FRnbzlw";
    private const string AuthSecret = "BTBZMqHH6r4Tts7J_aSIgg";
    private const string Expected =
        "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";

    private static byte[] B(string s) => PushBase64.TryDecode(s)!;

    private static ECDiffieHellman Key(string priv, string pub)
    {
        var q = B(pub);
        return ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = B(priv),
            Q = new ECPoint { X = q[1..33], Y = q[33..] },
        });
    }

    [Fact]
    public void Encrypt_MatchesTheRfc8291Example()
    {
        using var sender = Key(SenderPrivate, SenderPublic);

        var body = WebPushSender.Encrypt(Encoding.UTF8.GetBytes(Plaintext), B(DevicePublic), B(AuthSecret), sender, B(Salt));

        Assert.Equal(Expected, PushBase64.Encode(body));
    }

    [Fact]
    public void Encrypt_WithAFreshKey_DecryptsOnTheDevice()
    {
        var body = WebPushSender.Encrypt(Encoding.UTF8.GetBytes("Lachs auftauen"), B(DevicePublic), B(AuthSecret));

        using var device = Key(DevicePrivate, DevicePublic);
        Assert.Equal("Lachs auftauen", Encoding.UTF8.GetString(Decrypt(body, device, B(AuthSecret))));
    }

    [Fact]
    public async Task Send_PostsTheEncryptedMessageWithVapid_AndReadsGone()
    {
        using var keys = new PushKeys(PushBase64.Encode(NewKey()));
        using var handler = new Capture(HttpStatusCode.Created);
        var sender = new WebPushSender(new Clients(handler), keys, TimeProvider.System, NullLogger<WebPushSender>.Instance);
        var device = new PushEndpoint("https://fcm.googleapis.com/fcm/send/abc", DevicePublic, AuthSecret);

        var outcome = await sender.SendAsync(device, new PushMessage("Daran denken", "Lachs auftauen", "/"), "https://daolicious.example", CancellationToken.None);

        Assert.Equal(PushOutcome.Sent, outcome);
        var request = handler.Request!;
        Assert.Equal("aes128gcm", Assert.Single(request.Content!.Headers.ContentEncoding));
        Assert.True(request.Headers.Contains("TTL"));
        var auth = request.Headers.GetValues("Authorization").Single();
        Assert.StartsWith("vapid t=", auth, StringComparison.Ordinal);
        Assert.Contains($"k={keys.PublicKey}", auth, StringComparison.Ordinal);

        // The token is signed by the configured key for the push service's origin.
        var jwt = auth["vapid t=".Length..auth.IndexOf(',', StringComparison.Ordinal)].Split('.');
        using var verify = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = Point(B(keys.PublicKey!)) });
        Assert.True(verify.VerifyData(
            Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), B(jwt[2]), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        using var claims = JsonDocument.Parse(B(jwt[1]));
        Assert.Equal("https://fcm.googleapis.com", claims.RootElement.GetProperty("aud").GetString());
        Assert.Equal("https://daolicious.example", claims.RootElement.GetProperty("sub").GetString());

        // The device reads the notification the service worker shows.
        using var deviceKey = Key(DevicePrivate, DevicePublic);
        using var payload = JsonDocument.Parse(Decrypt(handler.Body!, deviceKey, B(AuthSecret)));
        Assert.Equal("Lachs auftauen", payload.RootElement.GetProperty("body").GetString());
        Assert.Equal("/", payload.RootElement.GetProperty("url").GetString());

        handler.Status = HttpStatusCode.Gone;
        Assert.Equal(PushOutcome.Gone, await sender.SendAsync(device, new PushMessage("t", "b", "/"), "https://x", CancellationToken.None));
        handler.Status = HttpStatusCode.TooManyRequests;
        Assert.Equal(PushOutcome.Failed, await sender.SendAsync(device, new PushMessage("t", "b", "/"), "https://x", CancellationToken.None));
    }

    [Fact]
    public void Keys_ReadPkcs8AndRawValues_AndRejectGarbage()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var pkcs8 = new PushKeys(Convert.ToBase64String(ec.ExportPkcs8PrivateKey()));
        using var raw = new PushKeys(PushBase64.Encode(ec.ExportParameters(true).D));
        using var none = new PushKeys(null);
        using var garbage = new PushKeys("not a key");

        Assert.True(pkcs8.IsConfigured);
        Assert.Equal(PushBase64.Encode(PushKeys.PublicKeyBytes(ec)), pkcs8.PublicKey);
        Assert.Equal(pkcs8.PublicKey, raw.PublicKey);
        Assert.False(none.IsConfigured);
        Assert.False(garbage.IsConfigured);
    }

    [Fact]
    public void Endpoint_OnlyHttpsWithWellFormedKeys()
    {
        Assert.NotNull(PushEndpoint.From("https://web.push.apple.com/abc", DevicePublic, AuthSecret));
        Assert.NotNull(PushEndpoint.From("https://fcm.googleapis.com/fcm/send/abc", DevicePublic, AuthSecret));
        Assert.NotNull(PushEndpoint.From("https://updates.push.services.mozilla.com/wpush/v2/abc", DevicePublic, AuthSecret));
        Assert.NotNull(PushEndpoint.From("https://wns2-am3p.notify.windows.com/w/?token=abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("https://push.example.net/abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("https://evilpush.apple.com.example.net/abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("https://notpush.apple.com/abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("https://web.push.apple.com:8443/abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("https://user@web.push.apple.com/abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("http://web.push.apple.com/abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("https://localhost/abc", DevicePublic, AuthSecret));
        Assert.Null(PushEndpoint.From("https://web.push.apple.com/abc", AuthSecret, AuthSecret));
        Assert.Null(PushEndpoint.From("https://web.push.apple.com/abc", DevicePublic, null));
    }

    private static byte[] NewKey()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return ec.ExportParameters(true).D!;
    }

    private static ECPoint Point(byte[] q) => new() { X = q[1..33], Y = q[33..] };

    /// <summary>The device side of RFC 8291, to read what was sent.</summary>
    private static byte[] Decrypt(byte[] body, ECDiffieHellman device, byte[] auth)
    {
        var salt = body[..16];
        var idLength = body[20];
        var senderPublic = body[21..(21 + idLength)];
        var cipher = body[(21 + idLength)..];
        using var sender = ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = Point(senderPublic) });
        var shared = device.DeriveRawSecretAgreement(sender.PublicKey);
        var devicePublic = device.ExportParameters(false);
        byte[] info = [.. "WebPush: info"u8, 0, 4, .. devicePublic.Q.X!, .. devicePublic.Q.Y!, .. senderPublic];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, auth, info);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, [.. "Content-Encoding: aes128gcm"u8, 0]);
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, [.. "Content-Encoding: nonce"u8, 0]);
        var plain = new byte[cipher.Length - 16];
#pragma warning disable CA5390 // the key is derived from the RFC's fixed test values on purpose
        using var aes = new AesGcm(cek, 16);
#pragma warning restore CA5390
        aes.Decrypt(nonce, cipher[..^16], cipher[^16..], plain);
        Assert.Equal(2, plain[^1]);
        return plain[..^1];
    }

    private sealed class Capture(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = status;

        public HttpRequestMessage? Request { get; private set; }

        public byte[]? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            return new HttpResponseMessage(Status);
        }
    }

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}

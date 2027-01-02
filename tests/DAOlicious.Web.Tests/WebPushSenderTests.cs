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
    private const string Salt = "DGv6ra1nlYgDCS1FRnbzlw";
    private const string Expected =
        "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";

    [Fact]
    public void Encrypt_MatchesTheRfc8291Example()
    {
        using var sender = PushDevice.Key(SenderPrivate, SenderPublic);

        var body = WebPushSender.Encrypt(Encoding.UTF8.GetBytes(Plaintext), PushDevice.B(PushDevice.Public), PushDevice.B(PushDevice.Auth), sender, PushDevice.B(Salt));

        Assert.Equal(Expected, PushBase64.Encode(body));
    }

    [Fact]
    public void Encrypt_WithAFreshKey_DecryptsOnTheDevice()
    {
        var body = WebPushSender.Encrypt(Encoding.UTF8.GetBytes("Lachs auftauen"), PushDevice.B(PushDevice.Public), PushDevice.B(PushDevice.Auth));

        using var device = PushDevice.Key(PushDevice.Private, PushDevice.Public);
        Assert.Equal("Lachs auftauen", Encoding.UTF8.GetString(PushDevice.Decrypt(body, device, PushDevice.B(PushDevice.Auth))));
    }

    [Fact]
    public async Task Send_PostsTheEncryptedMessageWithVapid_AndReadsGone()
    {
        using var keys = new PushKeys(PushBase64.Encode(NewKey()));
        using var handler = new Capture(HttpStatusCode.Created);
        var sender = new WebPushSender(new Clients(handler), keys, TimeProvider.System, NullLogger<WebPushSender>.Instance);
        var device = new PushEndpoint("https://fcm.googleapis.com/fcm/send/abc", PushDevice.Public, PushDevice.Auth);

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
        using var verify = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = PushDevice.Point(PushDevice.B(keys.PublicKey!)) });
        Assert.True(verify.VerifyData(
            Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), PushDevice.B(jwt[2]), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        using var claims = JsonDocument.Parse(PushDevice.B(jwt[1]));
        Assert.Equal("https://fcm.googleapis.com", claims.RootElement.GetProperty("aud").GetString());
        Assert.Equal("https://daolicious.example", claims.RootElement.GetProperty("sub").GetString());

        // The device reads the notification the service worker shows.
        using var deviceKey = PushDevice.Key(PushDevice.Private, PushDevice.Public);
        using var payload = JsonDocument.Parse(PushDevice.Decrypt(handler.Body!, deviceKey, PushDevice.B(PushDevice.Auth)));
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
        Assert.NotNull(PushEndpoint.From("https://web.push.apple.com/abc", PushDevice.Public, PushDevice.Auth));
        Assert.NotNull(PushEndpoint.From("https://fcm.googleapis.com/fcm/send/abc", PushDevice.Public, PushDevice.Auth));
        Assert.NotNull(PushEndpoint.From("https://updates.push.services.mozilla.com/wpush/v2/abc", PushDevice.Public, PushDevice.Auth));
        Assert.NotNull(PushEndpoint.From("https://wns2-am3p.notify.windows.com/w/?token=abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://push.example.net/abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://evilpush.apple.com.example.net/abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://notpush.apple.com/abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://web.push.apple.com:8443/abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://user@web.push.apple.com/abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("http://web.push.apple.com/abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://localhost/abc", PushDevice.Public, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://web.push.apple.com/abc", PushDevice.Auth, PushDevice.Auth));
        Assert.Null(PushEndpoint.From("https://web.push.apple.com/abc", PushDevice.Public, null));
    }

    private static byte[] NewKey()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return ec.ExportParameters(true).D!;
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

using System.Buffers.Binary;
using System.Buffers.Text;
using System.Formats.Cbor;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DAOlicious.App.Core;
using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The native app's sign-in against the real server, with a passkey made in the test in place
/// of the system's dialog: which origins count, and the files that name the app.
/// </summary>
public sealed partial class NativeAppSignInTests : IDisposable
{
    private const string Site = "https://dao.test";
    private const string Fingerprint =
        "00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF:00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF";
    private static readonly string AndroidOrigin = "android:apk-key-hash:"
        + Base64Url.EncodeToString(Convert.FromHexString(Fingerprint.Replace(":", "", StringComparison.Ordinal)));

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-appsignin-" + Guid.NewGuid().ToString("N"));

    public NativeAppSignInTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    public static TheoryData<string, SignInOutcome> Origins() => new()
    {
        { Site, SignInOutcome.Done },
        { AndroidOrigin, SignInOutcome.Done },
        { "https://evil.test", SignInOutcome.Refused },
        { "http://dao.test", SignInOutcome.Refused },
        { "android:apk-key-hash:" + Base64Url.EncodeToString(new byte[32]), SignInOutcome.Refused },
        { "android:apk-key-hash:", SignInOutcome.Refused },
    };

    [Theory]
    [MemberData(nameof(Origins))]
    public async Task OnlyThisSiteAndItsAppSignIn(string origin, SignInOutcome expected)
    {
        await using var factory = new Factory(_dir, Fingerprint);
        using var http = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(Site), HandleCookies = true });
        using var passkey = new TestPasskey(origin);
        passkey.AddAccount(factory.Services.GetRequiredService<AccountStore>());
        var client = new AppApiClient(http);
        using var session = new AppSession(client, passkey, new Memory(), "iPhone");

        Assert.Equal(expected, await session.SignInAsync());

        if (expected == SignInOutcome.Done)
        {
            Assert.Equal("Alex", session.Account?.Name);
            Assert.Equal("iPhone", (await client.MeAsync()).Device.Name);
            Assert.True(await session.SignOutAsync());
        }
        else
        {
            Assert.Null(client.Token);
        }
    }

    [Fact]
    public async Task WithoutCertificates_NoAndroidAppSignsIn()
    {
        await using var factory = new Factory(_dir);
        using var http = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(Site), HandleCookies = true });
        using var passkey = new TestPasskey(AndroidOrigin);
        passkey.AddAccount(factory.Services.GetRequiredService<AccountStore>());
        using var session = new AppSession(new AppApiClient(http), passkey, new Memory(), "Pixel");

        Assert.Equal(SignInOutcome.Refused, await session.SignInAsync());
    }

    [Theory]
    [InlineData(Site, Site, "/")]
    [InlineData(Site, null, "/sign-in?error=1")]
    [InlineData(Site, "https://evil.test", "/sign-in?error=1")]
    public async Task TheBrowserStillNeedsItsOriginHeader(string origin, string? sent, string expected)
    {
        await using var factory = new Factory(_dir, Fingerprint);
        using var http = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(Site),
            HandleCookies = true,
            AllowAutoRedirect = false,
        });
        using var passkey = new TestPasskey(origin);
        passkey.AddAccount(factory.Services.GetRequiredService<AccountStore>());
        var page = await http.GetStringAsync(new Uri("/sign-in", UriKind.Relative));
        var token = AntiforgeryField().Match(page).Groups[1].Value;
        using var options = await http.PostAsync(new Uri("/account/sign-in/options", UriKind.Relative), content: null);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["credential"] = await passkey.AssertAsync(await options.Content.ReadAsStringAsync()),
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/account/sign-in") { Content = form };
        if (sent is not null)
        {
            request.Headers.Add("Origin", sent);
        }

        using var answer = await http.SendAsync(request);

        Assert.Equal(expected, answer.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(Fingerprint)]
    [InlineData("00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff")]
    public async Task TheSiteNamesItsAppOnceItIsSigned(string configured)
    {
        await using var factory = new Factory(_dir, configured, "TEAM123456");
        using var http = factory.CreateClient();

        using var android = JsonDocument.Parse(await http.GetStringAsync(new Uri("/.well-known/assetlinks.json", UriKind.Relative)));
        var statement = Assert.Single(android.RootElement.EnumerateArray());
        Assert.Equal(
            ["delegate_permission/common.handle_all_urls", "delegate_permission/common.get_login_creds"],
            statement.GetProperty("relation").EnumerateArray().Select(r => r.GetString()));
        var target = statement.GetProperty("target");
        Assert.Equal("android_app", target.GetProperty("namespace").GetString());
        Assert.Equal("dev.daolicious.app", target.GetProperty("package_name").GetString());
        Assert.Equal(Fingerprint, target.GetProperty("sha256_cert_fingerprints")[0].GetString());

        using var apple = await http.GetAsync(new Uri("/.well-known/apple-app-site-association", UriKind.Relative));
        Assert.Equal("application/json", apple.Content.Headers.ContentType?.MediaType);
        Assert.Equal("""{"webcredentials":{"apps":["TEAM123456.dev.daolicious.app"]}}""", await apple.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/.well-known/assetlinks.json")]
    [InlineData("/.well-known/apple-app-site-association")]
    public async Task WithoutASignedApp_ThereIsNoFile(string path)
    {
        await using var factory = new Factory(_dir);
        using var http = factory.CreateClient();

        using var answer = await http.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    private sealed class Factory(string dir, string? certificate = null, string? team = null) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .UseSetting("Daolicious:NativeApp:AppleTeamId", team);
            if (certificate is not null)
            {
                _ = builder.UseSetting("Daolicious:NativeApp:AndroidCertificates:0", certificate);
            }
        }
    }

    private sealed class Memory : ISecretStore
    {
        private string? _secret;

        public Task<string?> ReadAsync() => Task.FromResult(_secret);

        public Task WriteAsync(string secret)
        {
            _secret = secret;
            return Task.CompletedTask;
        }

        public void Clear() => _secret = null;
    }

    /// <summary>An ES256 passkey for <see cref="Site"/> whose dialog signs the given origin.</summary>
    private sealed class TestPasskey(string origin) : IPasskeyDialog, IDisposable
    {
        private const string AccountId = "a1";
        private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private readonly byte[] _id = RandomNumberGenerator.GetBytes(16);

        public void AddAccount(AccountStore store) => Assert.True(store.TryCreate(new Account
        {
            Id = AccountId,
            Name = "Alex",
            SecurityStamp = "s1",
            CreatedAt = DateTimeOffset.UnixEpoch,
            Passkeys =
            [
                new StoredPasskey(
                    AccountStore.EncodeId(_id), AccountStore.EncodeId(PublicKey()), DateTimeOffset.UnixEpoch, SignCount: 0,
                    Transports: null, IsUserVerified: true, IsBackupEligible: false, IsBackedUp: false,
                    AttestationObject: "", ClientDataJson: "", Name: "Test"),
            ],
        }));

        public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default)
        {
            var asked = PasskeyRequest.Parse(optionsJson, new Uri(Site).Host);
            var clientData = JsonSerializer.SerializeToUtf8Bytes(new
            {
                type = "webauthn.get",
                challenge = Base64Url.EncodeToString(asked.Challenge.Span),
                origin,
            });

            // RP id hash, flags (user present and verified), sign count.
            var data = new byte[37];
            _ = SHA256.HashData(Encoding.UTF8.GetBytes(asked.RelyingParty), data);
            data[32] = 0x05;
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(33), 1);
            var signature = _key.SignData([.. data, .. SHA256.HashData(clientData)], HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            return Task.FromResult(new PasskeyAssertion(_id, clientData, data, signature, Encoding.UTF8.GetBytes(AccountId)).ToJson());
        }

        public void Dispose() => _key.Dispose();

        /// <summary>The public key in COSE form (EC2, ES256, P-256).</summary>
        private byte[] PublicKey()
        {
            var point = _key.ExportParameters(includePrivateParameters: false).Q;
            var cbor = new CborWriter(CborConformanceMode.Ctap2Canonical);
            cbor.WriteStartMap(5);
            cbor.WriteInt32(1);
            cbor.WriteInt32(2);
            cbor.WriteInt32(3);
            cbor.WriteInt32(-7);
            cbor.WriteInt32(-1);
            cbor.WriteInt32(1);
            cbor.WriteInt32(-2);
            cbor.WriteByteString(point.X!);
            cbor.WriteInt32(-3);
            cbor.WriteByteString(point.Y!);
            cbor.WriteEndMap();
            return cbor.Encode();
        }
    }
}

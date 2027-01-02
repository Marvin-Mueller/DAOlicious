using System.Security.Cryptography;
using DAOlicious.Web.Reminders;

namespace DAOlicious.Web.Tests;

/// <summary>A device that gets web pushes: its keys (RFC 8291, section 5) and how it reads a message.</summary>
internal static class PushDevice
{
    public const string Private = "q1dXpw3UpT5VOmu_cf_v6ih07Aems3njxI-JWgLcM94";
    public const string Public = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    public const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    public static byte[] B(string s) => PushBase64.TryDecode(s)!;

    public static ECDiffieHellman Key(string priv, string pub)
    {
        var q = B(pub);
        return ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = B(priv),
            Q = new ECPoint { X = q[1..33], Y = q[33..] },
        });
    }

    public static ECPoint Point(byte[] q) => new() { X = q[1..33], Y = q[33..] };

    /// <summary>The device side of RFC 8291, to read what was sent.</summary>
    public static byte[] Decrypt(byte[] body, ECDiffieHellman device, byte[] auth)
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
}

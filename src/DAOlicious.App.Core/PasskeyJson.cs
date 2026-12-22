using System.Buffers.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DAOlicious.App.Core;

/// <summary>
/// What a passkey dialog without a JSON interface needs from the server's request options.
/// Android's Credential Manager takes the JSON as it is, Apple's AuthenticationServices takes
/// the values one by one.
/// </summary>
/// <param name="Challenge">The server's one-time challenge.</param>
/// <param name="RelyingParty">The site the passkey belongs to.</param>
/// <param name="AllowedCredentials">Ids of the passkeys the server accepts; empty means any for the site.</param>
/// <param name="UserVerification"><c>required</c>, <c>preferred</c> or <c>discouraged</c>.</param>
public sealed record PasskeyRequest(
    ReadOnlyMemory<byte> Challenge,
    string RelyingParty,
    IReadOnlyList<ReadOnlyMemory<byte>> AllowedCredentials,
    string UserVerification)
{
    /// <summary>Reads WebAuthn request options.</summary>
    /// <param name="optionsJson">The options as JSON.</param>
    /// <param name="serverHost">The relying party when the options name none, as in the browser.</param>
    /// <exception cref="PasskeyException">The options cannot be read.</exception>
    public static PasskeyRequest Parse(string optionsJson, string serverHost)
    {
        try
        {
            using var json = JsonDocument.Parse(optionsJson);
            var root = json.RootElement;
            return new PasskeyRequest(
                Bytes(root.GetProperty("challenge")),
                Text(root, "rpId") ?? serverHost,
                root.TryGetProperty("allowCredentials", out var allowed) && allowed.ValueKind == JsonValueKind.Array
                    ? [.. allowed.EnumerateArray().Select(c => (ReadOnlyMemory<byte>)Bytes(c.GetProperty("id")))]
                    : [],
                Text(root, "userVerification") ?? "preferred");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new PasskeyException(PasskeyFailure.Failed, "unreadable_options", e);
        }
    }

    private static byte[] Bytes(JsonElement value) => Base64Url.DecodeFromChars(value.GetString());

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>A signed passkey assertion as raw values, as Apple's AuthenticationServices returns it.</summary>
/// <param name="CredentialId">Id of the passkey.</param>
/// <param name="ClientData">The signed client data (JSON bytes).</param>
/// <param name="AuthenticatorData">The authenticator's data.</param>
/// <param name="Signature">Signature over the two.</param>
/// <param name="UserHandle">Id of the account the passkey was made for.</param>
public sealed record PasskeyAssertion(
    ReadOnlyMemory<byte> CredentialId,
    ReadOnlyMemory<byte> ClientData,
    ReadOnlyMemory<byte> AuthenticatorData,
    ReadOnlyMemory<byte> Signature,
    ReadOnlyMemory<byte> UserHandle)
{
    /// <summary>The assertion as the browser's <c>PublicKeyCredential.toJSON()</c> writes it.</summary>
    public string ToJson()
    {
        var id = Text(CredentialId);
        return new JsonObject
        {
            ["id"] = id,
            ["rawId"] = id,
            ["type"] = "public-key",
            ["clientExtensionResults"] = new JsonObject(),
            ["response"] = new JsonObject
            {
                ["clientDataJSON"] = Text(ClientData),
                ["authenticatorData"] = Text(AuthenticatorData),
                ["signature"] = Text(Signature),
                ["userHandle"] = Text(UserHandle),
            },
        }.ToJsonString();
    }

    private static string Text(ReadOnlyMemory<byte> bytes) => Base64Url.EncodeToString(bytes.Span);
}

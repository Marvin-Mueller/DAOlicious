using System.Text;
using System.Text.Json;

namespace DAOlicious.App.Core.Tests;

/// <summary>WebAuthn JSON for dialogs that take and return single values.</summary>
public sealed class PasskeyJsonTests
{
    [Fact]
    public void ReadsTheServersOptions()
    {
        var asked = PasskeyRequest.Parse(
            """{"challenge":"AQID_-8","timeout":300000,"rpId":"dao.test","allowCredentials":[{"type":"public-key","id":"BAUG"}],"userVerification":"required"}""",
            "other.test");

        Assert.Equal([1, 2, 3, 255, 239], asked.Challenge.ToArray());
        Assert.Equal("dao.test", asked.RelyingParty);
        Assert.Equal([4, 5, 6], Assert.Single(asked.AllowedCredentials).ToArray());
        Assert.Equal("required", asked.UserVerification);
    }

    [Theory]
    [InlineData("""{"challenge":"AQID"}""")]
    [InlineData("""{"challenge":"AQID","rpId":null,"allowCredentials":[]}""")]
    public void FillsInWhatTheOptionsLeaveOut(string json)
    {
        var asked = PasskeyRequest.Parse(json, "dao.test");

        Assert.Equal("dao.test", asked.RelyingParty);
        Assert.Empty(asked.AllowedCredentials);
        Assert.Equal("preferred", asked.UserVerification);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"challenge":"not base64!"}""")]
    public void UnreadableOptions_AreAFailedDialog(string json) =>
        Assert.Equal(PasskeyFailure.Failed, Assert.Throws<PasskeyException>(() => PasskeyRequest.Parse(json, "dao.test")).Failure);

    [Fact]
    public void WritesTheAssertionLikeABrowser()
    {
        var assertion = new PasskeyAssertion(
            new byte[] { 255, 239 }, Encoding.UTF8.GetBytes("{}"), new byte[] { 1 }, new byte[] { 2 }, new byte[] { 3 });

        using var json = JsonDocument.Parse(assertion.ToJson());

        var root = json.RootElement;
        Assert.Equal("_-8", root.GetProperty("id").GetString());
        Assert.Equal("_-8", root.GetProperty("rawId").GetString());
        Assert.Equal("public-key", root.GetProperty("type").GetString());
        var response = root.GetProperty("response");
        Assert.Equal("e30", response.GetProperty("clientDataJSON").GetString());
        Assert.Equal("AQ", response.GetProperty("authenticatorData").GetString());
        Assert.Equal("Ag", response.GetProperty("signature").GetString());
        Assert.Equal("Aw", response.GetProperty("userHandle").GetString());
    }
}

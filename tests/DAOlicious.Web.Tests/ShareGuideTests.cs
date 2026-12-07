using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

public sealed class ShareGuideTests
{
    private const string Iphone =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 26_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.1 Mobile/15E148 Safari/604.1";
    private const string Android =
        "Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Mobile Safari/537.36";
    private const string Mac =
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.1 Safari/605.1.15";

    [Theory]
    [InlineData(Iphone, GuideDevice.Iphone)]
    [InlineData(Android, GuideDevice.Android)]
    public void Detects_the_phone_from_the_user_agent(string userAgent, GuideDevice expected) =>
        Assert.Equal(expected, ShareGuide.Detect(null, userAgent));

    [Theory]
    [InlineData(Mac)]
    [InlineData("")]
    [InlineData(null)]
    public void Computers_and_unknown_browsers_are_not_a_phone(string? userAgent) =>
        Assert.Null(ShareGuide.Detect(null, userAgent));

    [Theory]
    [InlineData("android", GuideDevice.Android)]
    [InlineData("IPHONE", GuideDevice.Iphone)]
    public void An_explicit_choice_wins_over_the_user_agent(string choice, GuideDevice expected) =>
        Assert.Equal(expected, ShareGuide.Detect(choice, choice == "android" ? Iphone : Android));

    [Fact]
    public void An_unknown_choice_falls_back_to_the_user_agent() =>
        Assert.Equal(GuideDevice.Android, ShareGuide.Detect("nokia", Android));

    [Fact]
    public void Address_names_the_device() =>
        Assert.Equal("/anleitung/teilen?geraet=android", ShareGuide.Address(GuideDevice.Android));
}

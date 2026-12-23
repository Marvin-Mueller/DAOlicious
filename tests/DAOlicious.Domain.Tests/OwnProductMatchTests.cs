using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Which kept products are the same kind of thing as a scanned one.</summary>
public sealed class OwnProductMatchTests
{
    private const string Scanned = "4006381333931";
    private const string Own = "2000000000022";

    private static ScanListLine Item(string name, string? barcode = Own) => new(name.ToUpperInvariant(), name.ToUpperInvariant(), barcode);

    private static bool Matches(string item, string product) => OwnProductMatch.Find(product, Scanned, [Item(item)]).Count == 1;

    [Theory]
    [InlineData("Milch", "Valflora Vollmilch UHT")]
    [InlineData("Laktosefreie Milch", "Vollmilch 3,5 %")]
    [InlineData("Milch laktosefrei", "Vollmilch")]
    [InlineData("Milch ohne Laktose", "Vollmilch")]
    [InlineData("Vegane Butter", "Die Butter")]
    [InlineData("Pflanzlicher Rahm", "Vollrahm")]
    [InlineData("Eis", "Eis Vanille")]
    [InlineData("Passierte Tomaten", "Tomaten passierte Bio")]
    [InlineData("Milch", "Mit Liebe Milch")]
    [InlineData("Bio Milch", "Vollmilch")]
    [InlineData("Milch", "Vollmilch 1 l past")]
    [InlineData("Milch", "Vollmilch laktosefrei")]
    [InlineData("Toast", "Toast Classic")]
    [InlineData("Wein", "Rotwein")]
    public void SameKind_Matches(string item, string product) => Assert.True(Matches(item, product));

    [Theory]
    [InlineData("Milch", "Milchschokolade")]
    [InlineData("Milch", "Keks mit Milch")]
    [InlineData("Oliven\u00F6l", "Thon in Oliven\u00F6l")]
    [InlineData("Eis", "Basmatireis")]
    [InlineData("Hafermilch", "Vollmilch")]
    [InlineData("Milch", "Alpenmilch Schokolade")]
    [InlineData("Milch", "Butterkeks Vollmilch")]
    [InlineData("Butter", "Butter Croissant")]
    [InlineData("Tomaten", "Tomaten Ketchup")]
    [InlineData("K\u00E4se", "K\u00E4se Kuchen")]
    [InlineData("Brot", "Brot Chips")]
    [InlineData("Wein", "Schwein")]
    [InlineData("Bio", "Bio Milch")]
    [InlineData("Passierte Tomaten", "Tomaten")]
    [InlineData("Laktosefrei", "Joghurt laktosefrei")]
    [InlineData("\u00C0 1", "\u00C0 1")]
    [InlineData("Milch", "")]
    public void AnotherKind_DoesNot(string item, string product) => Assert.False(Matches(item, product));

    [Theory]
    [InlineData("ohne")]
    [InlineData("in")]
    [InlineData("im")]
    [InlineData("aus")]
    [InlineData("an")]
    [InlineData("auf")]
    [InlineData("f\u00FCr")]
    [InlineData("zum")]
    [InlineData("zur")]
    [InlineData("von")]
    public void WhatFollowsAConnector_IsNotWhatTheProductIs(string connector) =>
        Assert.False(Matches("Milch", $"Pulver {connector} Milch"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(Scanned)]
    public void WithoutABarcode_OrTheScannedProductItself_IsNeverNamed(string? barcode) =>
        Assert.Empty(OwnProductMatch.Find("Vollmilch", Scanned, [Item("Milch", barcode)]));

    [Fact]
    public void TheMoreSpecificItem_ComesFirst_ThenByName()
    {
        var found = OwnProductMatch.Find("Bio Hafermilch", Scanned, [Item("Milch"), Item("Hafermilch"), Item("Bio Milch")]);

        Assert.Equal(["HAFERMILCH", "BIO MILCH", "MILCH"], found.Select(i => i.Key));

        var sameLength = OwnProductMatch.Find("Die Bio Milch", Scanned, [Item("Die Milch"), Item("Bio Milch")]);

        Assert.Equal(["BIO MILCH", "DIE MILCH"], sameLength.Select(i => i.Key));
    }
}

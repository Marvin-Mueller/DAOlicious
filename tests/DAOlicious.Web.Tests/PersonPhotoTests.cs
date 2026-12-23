using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Profile photos: one per person, kept in the household's folder, gone with the person.</summary>
public sealed partial class PersonPhotoTests : ProfileHostTestBase
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private PersonPhotoStore Photos => new(new HouseholdFolder(Dir));

    private string[] Files => Directory.Exists(Photos.Folder) ? [.. Directory.EnumerateFiles(Photos.Folder).Select(f => Path.GetFileName(f))] : [];

    [Fact]
    public async Task AChosenPhotoShowsForThePerson_AndReplacesTheOneBefore()
    {
        Assert.Equal(PersonPage, await SendAsync(Jpeg));
        var first = People.Find(LactoseOnly.Id)!.Photo!;
        Assert.Equal([first], Files);
        using (var photo = await Client.GetAsync(new Uri(RecipePhotoPaths.Person + first, UriKind.Relative)))
        {
            Assert.Equal((HttpStatusCode.OK, "image/jpeg"), (photo.StatusCode, photo.Content.Headers.ContentType?.MediaType));
            Assert.True(photo.Headers.CacheControl is { Private: true });
        }

        var page = await Client.GetStringAsync(new Uri(PersonPage, UriKind.Relative));
        Assert.Contains(RecipePhotoPaths.Person + first, page, StringComparison.Ordinal);

        Assert.Equal(PersonPage, await SendAsync(Jpeg));
        var second = People.Find(LactoseOnly.Id)!.Photo!;
        Assert.NotEqual(first, second);
        Assert.Equal([second], Files);
    }

    [Theory]
    [InlineData("<svg/>", "typ")]
    [InlineData("", "leer")]
    public async Task WhatIsNoPhoto_IsNamed_AndChangesNothing(string content, string problem)
    {
        _ = await SendAsync(Jpeg);
        var before = People.Find(LactoseOnly.Id)!.Photo!;

        Assert.Equal($"{PersonPage}?photo={problem}", await SendAsync(System.Text.Encoding.UTF8.GetBytes(content)));

        Assert.Equal(before, People.Find(LactoseOnly.Id)!.Photo);
        Assert.Equal([before], Files);
    }

    [Fact]
    public async Task Removing_BringsTheInitialBack_AndDeletesTheFile()
    {
        _ = await SendAsync(Jpeg);
        using var form = new FormUrlEncodedContent([new("__RequestVerificationToken", await TokenAsync()), new("id", LactoseOnly.Id)]);
        _ = await Client.PostAsync(new Uri(PersonPhotoEndpoints.RemovePath, UriKind.Relative), form);

        Assert.Null(People.Find(LactoseOnly.Id)!.Photo);
        Assert.Empty(Files);
        Assert.DoesNotContain("avatar__photo", await Client.GetStringAsync(new Uri(PersonPage, UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeletingThePerson_DeletesThePhoto()
    {
        _ = await SendAsync(Jpeg);
        using var form = new FormUrlEncodedContent([new("__RequestVerificationToken", await TokenAsync()), new("id", LactoseOnly.Id)]);
        _ = await Client.PostAsync(new Uri("/profile/delete", UriKind.Relative), form);

        Assert.Null(People.Find(LactoseOnly.Id));
        Assert.Empty(Files);
    }

    [Fact]
    public async Task SavingThePerson_KeepsThePhoto()
    {
        _ = await SendAsync(Jpeg);
        var photo = People.Find(LactoseOnly.Id)!.Photo;

        Assert.Equal(photo, People.Save(LactoseOnly.Id, "Neu", IntoleranceSettings.Default).Photo);
    }

    /// <summary>What was typed survives a new photo (js keeps an element whose data-permanent stays), but not a saved change.</summary>
    [Fact]
    public async Task TheFormsKey_ChangesWithTheSavedValues_NotWithThePhoto()
    {
        var before = await FormKeyAsync();
        _ = await SendAsync(Jpeg);
        Assert.Equal(before, await FormKeyAsync());

        _ = People.Save(LactoseOnly.Id, "Neu", LactoseOnly.Settings);
        Assert.NotEqual(before, await FormKeyAsync());
    }

    [Fact]
    public void AGuestOfOneMeal_AndAnUnknownPerson_GetNoPhoto()
    {
        var guest = People.SaveGuest(null, "Gast", IntoleranceSettings.Default, [], new GuestVisit("i1", new DateOnly(2099, 1, 1)))!;
        using var content = new MemoryStream(Jpeg);

        Assert.Null(Photos.Set(People, guest.Id, content, Jpeg.Length));
        Assert.Null(Photos.Set(People, "nobody", content, Jpeg.Length));
        Assert.Empty(Files);
    }

    [Theory]
    [InlineData("x'); color: red", null)]
    [InlineData("../profiles.json", null)]
    [InlineData(null, null)]
    [InlineData("0a.jpg", "/profile/photo/0a.jpg")]
    public void OnlyAFileNameBecomesAPath(string? name, string? path) => Assert.Equal(path, RecipePhotoPaths.OfPerson(name));

    [Theory]
    [InlineData("robin", "R")]
    [InlineData(" élise", "É")]
    [InlineData("🐻 Bär", "🐻")]
    [InlineData("  ", "?")]
    public void TheInitial_IsTheFirstWholeCharacter(string name, string initial) =>
        Assert.Equal(initial, Components.UI.Avatar.Of(name));

    private string PersonPage => RecipeEndpoints.PersonPath(LactoseOnly.Id);

    private async Task<string> SendAsync(byte[] photo)
    {
        using var token = new StringContent(await TokenAsync());
        using var id = new StringContent(LactoseOnly.Id);
        using var file = new ByteArrayContent(photo);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent
        {
            { token, "__RequestVerificationToken" },
            { id, "id" },
            { file, "file", "me.jpg" },
        };
        using var answer = await Client.PostAsync(new Uri(PersonPhotoEndpoints.SetPath, UriKind.Relative), form);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        return answer.Headers.Location!.ToString();
    }

    private async Task<string> TokenAsync() =>
        Token().Match(await Client.GetStringAsync(new Uri(PersonPage, UriKind.Relative))).Groups[1].Value;

    private async Task<string> FormKeyAsync() =>
        FormKey().Match(await Client.GetStringAsync(new Uri(PersonPage, UriKind.Relative))).Groups[1].Value;

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex Token();

    [GeneratedRegex("class=\"person-form\"[^>]*data-permanent=\"([0-9A-F]{16})\"")]
    private static partial Regex FormKey();
}

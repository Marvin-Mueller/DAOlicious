using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>Delete with undo: hidden at once, restorable, gone for good after the keep period.</summary>
public sealed class RecipeTrashTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-trash-");
    private readonly Clock _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
    private readonly Commands _commands = new();
    private readonly RecipeExtrasStore _extras;
    private readonly RecipePhotoStore _photos;
    private readonly RecipeVoiceStore _voices;
    private readonly RecipeTrash _trash;

    public RecipeTrashTests()
    {
        _ = Directory.CreateDirectory(Path.Combine(_dir, "recipe-images"));
        _extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        _photos = new RecipePhotoStore(Path.Combine(_dir, RecipePhotoStore.FolderName));
        _voices = new RecipeVoiceStore(new HouseholdFolder(_dir));
        var paths = new OpsPaths(
            Path.Combine(_dir, "recipes.db"), Path.Combine(_dir, "profiles.json"), Path.Combine(_dir, "groups.json"),
            Path.Combine(_dir, "recipe-images"), "test", _clock.GetUtcNow());
        _trash = new RecipeTrash(
            _commands, _extras, _photos, _voices, new ShoppingListStore(Path.Combine(_dir, "shopping-list.json")),
            paths, _clock, NullLogger<RecipeTrash>.Instance);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Delete_HidesOnly_AndRestoreBringsBack()
    {
        _extras.SetFavorite("gratin", favorite: true);

        _trash.Delete("gratin");
        Assert.True(_extras.Get("gratin").DeletedAt.HasValue);
        Assert.Empty(_commands.Deleted);

        _trash.Restore("gratin");
        Assert.Null(_extras.Get("gratin").DeletedAt);
        Assert.True(_extras.Get("gratin").Favorite);
    }

    [Fact]
    public void Purge_AfterKeepDays_RemovesRowImagePhotosAndExtras()
    {
        File.WriteAllText(Path.Combine(_dir, "recipe-images", "gratin.jpg"), "jpg");
        var (_, photo) = _photos.Save(new MemoryStream(RecipeMediaTests.Jpeg), RecipeMediaTests.Jpeg.Length);
        _extras.AddPhotos("gratin", [photo!]);
        var (_, voice) = _voices.Save(new MemoryStream(FamilyVoiceTests.Mp4), FamilyVoiceTests.Mp4.Length);
        _ = _extras.AddVoice("gratin", new VoiceRecording(voice, new DateOnly(2026, 12, 7)));
        _trash.Delete("gratin");

        _clock.Now = _clock.Now.AddDays(RecipeTrash.KeepDays - 1);
        Assert.Equal(0, _trash.Purge());

        _clock.Now = _clock.Now.AddDays(1);
        Assert.Equal(1, _trash.Purge());
        Assert.Equal(["gratin"], _commands.Deleted);
        Assert.False(File.Exists(Path.Combine(_dir, "recipe-images", "gratin.jpg")));
        Assert.Null(_photos.Find(photo));
        Assert.Null(_voices.Find(voice));
        Assert.True(_extras.Get("gratin").IsEmpty);
    }

    [Fact]
    public void Purge_NeverLeavesTheImagesFolder()
    {
        File.WriteAllText(Path.Combine(_dir, "profiles.json"), "[]");
        _commands.ImagePath = "/recipe-images/../profiles.json";
        _trash.Delete("gratin");
        _clock.Now = _clock.Now.AddDays(RecipeTrash.KeepDays);

        _ = _trash.Purge();

        Assert.True(File.Exists(Path.Combine(_dir, "profiles.json")));
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Commands : IRecipeCommands
    {
        public List<string> Deleted { get; } = [];

        public string? ImagePath { get; set; } = "/recipe-images/gratin.jpg";

        public RecipeDeletion? Delete(string id)
        {
            Deleted.Add(id);
            return new RecipeDeletion(id, id, ImagePath);
        }
    }
}

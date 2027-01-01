using System.Buffers.Binary;
using DAOlicious.Data;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using Xunit;

namespace DAOlicious.Web.Tests;

/// <summary>Which photos are large enough for the first sheet of a printed menu or cookbook.</summary>
public sealed class RecipePhotoFilesTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-photofiles-");
    private readonly RecipePhotoFiles _files;

    public RecipePhotoFilesTests()
    {
        _files = In(_dir);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    /// <summary>The photo files of a data folder.</summary>
    internal static RecipePhotoFiles In(string folder) => new(
        new RecipePhotoStore(Path.Combine(folder, RecipePhotoStore.FolderName)),
        new OpsPaths(Path.Combine(folder, "recipes.db"), "", "", Path.Combine(folder, "recipe-images"), "test", DateTimeOffset.UnixEpoch));

    /// <summary>Stores the beginning of a PNG of that width as a downloaded photo and returns its web path.</summary>
    internal static string Store(string folder, string name, int width)
    {
        var images = Directory.CreateDirectory(Path.Combine(folder, "recipe-images")).FullName;
        File.WriteAllBytes(Path.Combine(images, name), Png(width));
        return "/recipe-images/" + name;
    }

    private static byte[] Png(int width)
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', .. new byte[17]];
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        return png;
    }

    public static TheoryData<string, string, int?> Pictures() => new()
    {
        { "png", Convert.ToHexString(Png(1400)), 1400 },
        { "gif", "474946383961_2003_9001_000000", 800 },
        // A block of six bytes before the frame header, then one with a fill byte in front.
        { "jpeg", "FFD8_FFE00006AABBCCDD_FFFFC2000B08_0190_0258_03000000000000000000", 600 },
        { "jpeg with its tables first", "FFD8_FFC400040000_FFC0000B08_0190_0320_030000000000000000000000", 800 },
        { "jpeg cut off", "FFD8_FFE0FFFF_00000000000000000000000000000000000000000000000000000000", null },
        { "webp with extras", "52494646000000005745425056503858_0A00000000000000_570200_8F0100", 600 },
        { "webp lossless", "5249464600000000574542505650384C_000000002F_1F43_630000000000000000", 800 },
        { "webp plain", "52494646000000005745425056503820_000000000000009D012A_5802_9001", 600 },
        { "text", "3C7376673E", null },
    };

    [Theory]
    [MemberData(nameof(Pictures))]
    public void Width_ComesFromTheFirstBytes(string kind, string bytes, int? width)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        using var picture = new MemoryStream(Convert.FromHexString(bytes.Replace("_", "", StringComparison.Ordinal)));

        Assert.True(ImageWidth.Read(picture) == width, kind);
    }

    [Theory]
    [InlineData(799, false)]
    [InlineData(800, true)]
    public void FillsASheet_From800Pixels(int width, bool fills) => Assert.Equal(fills, _files.FillsASheet(Store(_dir, "a.png", width)));

    [Fact]
    public void FillsASheet_WithoutAPhotoNot_ButWithOneNobodyCanMeasure()
    {
        Assert.False(_files.FillsASheet(null));
        Assert.True(_files.FillsASheet("/recipe-images/gone.jpg"));
    }

    [Fact]
    public void Menu_TakesTheFirstLargePhoto_AndNoneWhenAllAreSmall()
    {
        var day = new DateOnly(2026, 12, 7);
        MenuBooklet Menu(params string?[] images)
        {
            return new([new MenuDay(day, [.. images.Select((image, i) =>
                new MenuDish(new PlannedMeal($"m{i}", day, MealSlot.Dinner, $"r{i}", "Gericht", "luca"), "Gericht", null, null, null, false) { Image = image })])], [], []);
        }

        var small = Store(_dir, "small.png", 600);
        var large = Store(_dir, "large.png", 1400);

        Assert.Equal(large, Menu(null, small, large).PhotoFrom(_files));
        Assert.Null(Menu(small, null).PhotoFrom(_files));
    }
}

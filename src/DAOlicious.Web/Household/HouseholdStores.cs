using DAOlicious.Web.History;
using DAOlicious.Web.Diary;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Household;

/// <summary>
/// One household's folder and the stores that read and write it (ADR 0036, decision 3).
/// Created once per household by <see cref="HouseholdRegistry"/> and kept, so every store's
/// file cache and the household's gate live as long as the app.
/// </summary>
public sealed class HouseholdStores
{
    /// <summary>Builds the stores of one household; nothing is read until a store is used.</summary>
    /// <param name="id">The household's id (<see cref="HouseholdRegistry.HomeId"/> for household one).</param>
    /// <param name="folder">The household's folder with its gate (ADR 0027).</param>
    /// <param name="clock">Clock for stores that stamp entries (share link).</param>
    /// <param name="profilesFileName">File name of the people, <c>profiles.json</c> unless configured.</param>
    /// <param name="recipes">The household's own recipe DB, or null for the app's shared one.</param>
    /// <param name="draftsRoot">
    /// Folder of the household's import drafts (ADR 0011); null = <c>import-drafts</c> in its
    /// folder. Household one keeps its drafts next to the recipe DB, where they always were.
    /// </param>
    /// <param name="zone">The household's time zone for its "today" (UTC when not given).</param>
    /// <param name="logger">Where a restock line that could not be stored is reported.</param>
    public HouseholdStores(
        string id,
        HouseholdFolder folder,
        TimeProvider clock,
        string profilesFileName = "profiles.json",
        HouseholdRecipes? recipes = null,
        string? draftsRoot = null,
        TimeZoneInfo? zone = null,
        ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(clock);
        Id = id;
        Folder = folder;
        ProfilesFileName = profilesFileName;
        Recipes = recipes;
        var gate = folder.Gate;
        var stamp = folder.Stamp;
        var local = zone ?? TimeZoneInfo.Utc;
        DateOnly DayBefore(TimeSpan ago)
        {
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow() - ago, local).DateTime);
        }

        DateOnly Today()
        {
            return DayBefore(TimeSpan.Zero);
        }

        People = new ProfileStore(folder.PathOf(profilesFileName), gate, Today, stamp);
        PersonPhotos = new PersonPhotoStore(folder);
        Voices = new RecipeVoiceStore(folder);
        Groups = new GroupStore(folder.PathOf(GroupsFileName), gate, stamp);
        Products = new ShoppingProductStore(folder) { Removed = product => Bought!.Stop(product) };
        Bought = new BoughtProductStore(folder, Products);
        Checked = new CheckedProductStore(folder);
        Markets = new MarketStore(folder.PathOf(MarketStore.FileName), folder.PathOf(MarketStore.FavouritesFileName), gate, stamp);
        Habits = new BuyingHabitStore(folder, DayBefore);
        // A new line starts at the market its item is usually bought at (48b, 11c's memory).
        ShoppingList = new ShoppingListStore(folder.PathOf(ShoppingListStore.FileName), gate, stamp)
        {
            Clock = clock,
            UsualMarket = key => Products.UsualMarketId(key, Markets.Favourites()),
            Habits = Habits,
            RunningLow = () => Habits.Due(Pantry!.All(), Staples!.All()),
            Offered = keys => Habits.Offered(keys, Pantry!.All()),
            Noting = write => this.Record(HistorySource.Restock, clock.GetUtcNow(), write, only: "list"),
            Logger = logger,
        };
        Aisles = new ShoppingAisleMemory(folder);
        Staples = new StapleStore(folder) { Unmarked = Habits.Stop };
        Pantry = new PantryStore(folder, Staples, ShoppingList, Habits);
        Diary = new DiaryStore(folder.PathOf(DiaryStore.FileName), gate, stamp);
        MealPlan = new MealPlanStore(folder);
        Votes = new DishVoteStore(folder);
        PlanSettings = new PlanSettingsStore(folder);
        BorderTrip = new BorderTripStore(folder);
        ExportSlips = new ExportSlipStore(folder);
        Areas = new FeatureAreaStore(folder)
        {
            Traces = () => HouseholdSettling.Traces(this),
            Today = Today,
            Logger = logger,
        };
        Occasions = new OccasionStore(folder);
        SavedMenus = new SavedMenuStore(folder);
        MenuDesigns = new MenuDesignStore(folder);
        Cookbook = new Cookbooks.CookbookStore(folder);
        MarketNotes = new MarketNoteStore(folder.PathOf(MarketNoteStore.FileName), gate, stamp);
        Prices = new ShoppingPriceStore(folder.PathOf(ShoppingPriceStore.FileName), gate, stamp);
        ReceiptAliases = new ReceiptAliasStore(folder.PathOf(ReceiptAliasStore.FileName), gate, stamp);
        WalkOrders = new MarketWalkOrderStore(folder.PathOf(MarketWalkOrderStore.FileName), gate, stamp);
        Learning = new TripLearning(ShoppingList, Markets, WalkOrders, Checked, Bought, Today);
        Share = new ShoppingShareStore(folder.PathOf(ShoppingShareStore.FileName), clock, gate, stamp);
        Extras = new RecipeExtrasStore(folder.PathOf(RecipeExtrasStore.FileName), gate, stamp);
        Drafts = new Import.DraftStore(draftsRoot ?? folder.PathOf(DraftsFolderName), clock);
        GuestInvites = new GuestInviteStore(folder.PathOf(GuestInviteStore.FileName), clock, gate, stamp);
        Menus = new MenuStore(folder.PathOf(MenuStore.FileName), gate, stamp);
        Restaurants = new RestaurantStore(folder);
        HostGuides = new HostGuideStore(folder);
        SubstituteExperience = new SubstituteExperienceStore(folder.PathOf(SubstituteExperienceStore.FileName), gate, stamp);
        SubstitutePicks = new SubstitutePickStore(folder.PathOf(SubstitutePickStore.FileName), gate, stamp);
        CookNow = new CookNowStore(folder);
        Reminders = new Reminders.ReminderStore(folder);
        CookTogether = new CookTogetherStore(folder);
        History = new HistoryStore(folder);
        Cooked = new CookedStore(folder);
    }

    /// <summary>What the app added or took out lately, to undo it (docs/features/history.md).</summary>
    public HistoryStore History { get; }

    /// <summary>The stores whose rows <see cref="HouseholdRecording"/> compares; a new one only has to be added here.</summary>
    internal IReadOnlyList<IHistoryRows> HistoryRows =>
        [ShoppingList.HistoryRows, Pantry.HistoryRows, Prices.HistoryRows, Products.HistoryRows, Bought.HistoryRows, ReceiptAliases.HistoryRows, ExportSlips.HistoryRows];

    /// <summary>
    /// Week plan, occasions and invitations: compared only for a write that asks for them
    /// (<c>withPlan</c>), so that a cooking or a scan never takes a planned dish along by accident.
    /// </summary>
    internal IReadOnlyList<IHistoryRows> PlanRows => [MealPlan.HistoryRows, Occasions.HistoryRows, GuestInvites.HistoryRows];

    /// <summary>Every store an entry may hold rows of, for undoing it.</summary>
    internal IReadOnlyList<IHistoryRows> AllHistoryRows => [.. HistoryRows, .. PlanRows];

    /// <summary>Folder name of the import drafts inside a household's folder.</summary>
    public const string DraftsFolderName = "import-drafts";

    /// <summary>The household's import drafts from photos, PDFs and text (ADR 0011), private to it (ADR 0036).</summary>
    public Import.DraftStore Drafts { get; }

    /// <summary>File name of the saved groups.</summary>
    public const string GroupsFileName = "groups.json";

    /// <summary>Profile photos of the people.</summary>
    public PersonPhotoStore PersonPhotos { get; }

    /// <summary>Recordings of people telling a recipe.</summary>
    public RecipeVoiceStore Voices { get; }

    /// <summary>Menus read from photos, rated per dish.</summary>
    public MenuStore Menus { get; }

    /// <summary>Restaurants with what each person had there and how it went.</summary>
    public RestaurantStore Restaurants { get; }

    /// <summary>Links for whoever cooks for the household (docs/features/host-guide.md).</summary>
    public HostGuideStore HostGuides { get; }

    /// <summary>The household's id.</summary>
    public string Id { get; }

    /// <summary>
    /// The household's own recipe DB (the agent's demo household, ADR 0038), or null: then it
    /// reads the app's shared <c>recipes.db</c> (ADR 0036 decision 5).
    /// </summary>
    public HouseholdRecipes? Recipes { get; }

    /// <summary>File name of the people in <see cref="Folder"/> (<c>profiles.json</c> unless configured).</summary>
    public string ProfilesFileName { get; }

    /// <summary>The household's folder and gate.</summary>
    public HouseholdFolder Folder { get; }

    /// <summary>People and their settings.</summary>
    public ProfileStore People { get; }

    /// <summary>Saved groups.</summary>
    public GroupStore Groups { get; }

    /// <summary>The shopping list.</summary>
    public ShoppingListStore ShoppingList { get; }

    /// <summary>Remembered aisles per item.</summary>
    public ShoppingAisleMemory Aisles { get; }

    /// <summary>"Our product" per item and market.</summary>
    public ShoppingProductStore Products { get; }

    /// <summary>What was bought last per item and market.</summary>
    public BoughtProductStore Bought { get; }

    /// <summary>What a trip tells by itself: its market and the products bought again.</summary>
    public TripLearning Learning { get; }

    /// <summary>The products checked last in the scan sheet.</summary>
    public CheckedProductStore Checked { get; }

    /// <summary>What is at home (pantry, docs/features/pantry.md).</summary>
    public PantryStore Pantry { get; }

    /// <summary>What the household buys how often (docs/features/restock.md point 7).</summary>
    public BuyingHabitStore Habits { get; }

    /// <summary>The household's staples.</summary>
    public StapleStore Staples { get; }

    /// <summary>Food and symptom diary.</summary>
    public DiaryStore Diary { get; }

    /// <summary>The week plan.</summary>
    public MealPlanStore MealPlan { get; }

    /// <summary>Votes on tonight's dish (docs/features/dish-vote.md).</summary>
    public DishVoteStore Votes { get; }

    /// <summary>Household settings of the week plan (weekly budget, docs/features/budget.md).</summary>
    public PlanSettingsStore PlanSettings { get; }

    /// <summary>Who comes along when shopping abroad (docs/features/shopping-abroad.md).</summary>
    public BorderTripStore BorderTrip { get; }

    /// <summary>Export slips of receipts from abroad (docs/features/shopping-abroad.md).</summary>
    public ExportSlipStore ExportSlips { get; }

    /// <summary>The areas of the app the household switched off (ADR 0078).</summary>
    public FeatureAreaStore Areas { get; }

    /// <summary>Named meal slots with a serving time (occasions, docs/features/occasions.md).</summary>
    public OccasionStore Occasions { get; }

    /// <summary>Menus kept under a name (docs/features/menu-booklet.md).</summary>
    public SavedMenuStore SavedMenus { get; }

    /// <summary>Own print designs of the menu (docs/features/menu-booklet.md).</summary>
    public MenuDesignStore MenuDesigns { get; }

    /// <summary>How the printed cookbook looks (docs/features/printed-cookbook.md).</summary>
    public Cookbooks.CookbookStore Cookbook { get; }

    /// <summary>Markets near the household and favourites.</summary>
    public MarketStore Markets { get; }

    /// <summary>Notes per market.</summary>
    public MarketNoteStore MarketNotes { get; }

    /// <summary>Paid prices per item and market.</summary>
    public ShoppingPriceStore Prices { get; }

    /// <summary>Receipt texts remembered for shopping-list items.</summary>
    public ReceiptAliasStore ReceiptAliases { get; }

    /// <summary>Own walking order per market.</summary>
    public MarketWalkOrderStore WalkOrders { get; }

    /// <summary>The shared shopping-list link.</summary>
    public ShoppingShareStore Share { get; }

    /// <summary>What the household adds to recipes (favourites, notes, photos, tried marks).</summary>
    public RecipeExtrasStore Extras { get; }

    /// <summary>Which substitutes worked for the household; reorders substitutes only.</summary>
    public SubstituteExperienceStore SubstituteExperience { get; }

    /// <summary>The substitute picked per recipe and ingredient (docs/features/substitutes.md decision 7).</summary>
    public SubstitutePickStore SubstitutePicks { get; }

    /// <summary>Devices that get the daily reminder (docs/plans/reminders.md).</summary>
    public Reminders.ReminderStore Reminders { get; }

    /// <summary>The recipe two people are cooking right now (docs/features/cooking-together.md).</summary>
    public CookTogetherStore CookTogether { get; }

    /// <summary>What the devices are cooking, to go on with on another one (docs/features/cooking-on-another-device.md).</summary>
    public CookNowStore CookNow { get; }

    /// <summary>What was cooked in the last hours, to undo it (docs/features/after-cooking.md).</summary>
    public CookedStore Cooked { get; }

    /// <summary>Invitation links for guests of one meal (docs/features/guests.md).</summary>
    public GuestInviteStore GuestInvites { get; }
}

/// <summary>A recipe DB of a household's own, with its photo folder (ADR 0038 demo household).</summary>
/// <param name="Query">Reads recipes.</param>
/// <param name="Commands">Changes recipes (delete, restore, servings).</param>
/// <param name="Products">Reads checked products.</param>
/// <param name="Photos">The household's own recipe photos.</param>
/// <param name="StorageRules">How long opened foods keep (docs/features/pantry.md point 5), exported with the DB.</param>
public sealed record HouseholdRecipes(
    DAOlicious.Data.IRecipeQuery Query,
    DAOlicious.Data.IRecipeCommands Commands,
    DAOlicious.Data.IProductQuery Products,
    RecipePhotoStore Photos,
    DAOlicious.Data.IStorageRules StorageRules)
{
    /// <summary>What the nightly search found (ADR 0094); empty for a DB the search does not write.</summary>
    public required DAOlicious.Data.IDiscoveries Discoveries { get; init; }

    /// <summary>Names of the recipes the portals have (ADR 0094); empty for a DB the search does not write.</summary>
    public required DAOlicious.Data.IWebRecipes WebRecipes { get; init; }

    /// <summary>The DB file, whose write time tells open pages that recipes changed (ADR 0089).</summary>
    public string? DbPath { get; init; }

    /// <summary>The recipe DB at <paramref name="dbPath"/> and the photos in <paramref name="photosPath"/>.</summary>
    /// <param name="dbPath">The recipe DB.</param>
    /// <param name="photosPath">The folder of own recipe photos.</param>
    /// <param name="household">
    /// The household whose recipes a shared DB shows (memberships, ADR 0036 decision 5), or null
    /// for a DB of the household's own: every row is its.
    /// </param>
    public static HouseholdRecipes At(string dbPath, string photosPath, string? household = null) => new(
        new DAOlicious.Data.SqliteRecipeQuery($"Data Source={dbPath}", household),
        new DAOlicious.Data.SqliteRecipeCommands($"Data Source={dbPath}", household),
        new DAOlicious.Data.SqliteProductQuery($"Data Source={dbPath}", household),
        new RecipePhotoStore(photosPath),
        new DAOlicious.Data.SqliteStorageRules($"Data Source={dbPath}"))
    {
        DbPath = dbPath,
        Discoveries = new DAOlicious.Data.SqliteDiscoveries($"Data Source={dbPath}"),
        WebRecipes = new DAOlicious.Data.SqliteWebRecipes($"Data Source={dbPath}"),
    };
}

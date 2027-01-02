using DAOlicious.Web.Accounts;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Operations;

/// <summary>
/// The household's data files next to the profiles, in one place: the backup bundle
/// (<see cref="BackupArchive"/>) writes each of them and <c>deploy/restore-data.sh</c> puts
/// each of them back. A new file store adds its file name here; a test checks that every
/// store's file name is listed, so no data silently drops out of the backup.
/// Profiles and groups are not listed: their paths are configured (<see cref="OpsPaths"/>).
/// </summary>
public static class DataFiles
{
    /// <summary>File names next to the profiles that the backup carries when present.</summary>
    public static IReadOnlyList<string> NextToProfiles { get; } =
    [
        ShoppingListStore.FileName,
        ShoppingListStore.TripFileName,
        ShoppingListStore.TogetherFileName,
        ShoppingShareStore.FileName,
        MealPlanStore.FileName,
        DishVoteStore.FileName,
        // Devices that get the daily reminder (ADR 0049): push endpoints and keys, no content.
        DAOlicious.Web.Reminders.ReminderStore.FileName,
        PlanSettingsStore.FileName,
        // How the household's kitchen cooks (docs/plans/kitchen-fit.md).
        DAOlicious.Web.Kitchens.KitchenStore.FileName,
        BorderTripStore.FileName,
        ExportSlipStore.FileName,
        // Areas of the app the household switched off (ADR 0078).
        DAOlicious.Web.Household.FeatureAreaStore.FileName,
        // The last day each area was used, for "hide this area?" on the start page.
        DAOlicious.Web.Household.AreaUseStore.FileName,
        OccasionStore.FileName,
        SavedMenuStore.FileName,
        MenuDesignStore.FileName,
        Cookbooks.CookbookStore.FileName,
        // Food and symptom diary: health data per person (ADR 0025).
        DAOlicious.Web.Diary.DiaryStore.FileName,
        MarketStore.FileName,
        MarketStore.FavouritesFileName,
        MarketNoteStore.FileName,
        // Menus read from photos: dish names and flags only, no photo.
        DAOlicious.Web.EatingOut.MenuStore.FileName,
        // Restaurants and what each person had there: household data, never shared.
        DAOlicious.Web.EatingOut.RestaurantStore.FileName,
        // Links for whoever cooks for the household (token hashes and person ids only).
        DAOlicious.Web.EatingOut.HostGuideStore.FileName,
        MarketWalkOrderStore.FileName,
        // Ticks of past trips and aisles written down: how the household walks each store (ADR 0079).
        MarketWalkOrderStore.WalksFileName,
        MarketWalkOrderStore.AislesFileName,
        ShoppingPriceStore.FileName,
        Shopping.Receipts.ReceiptAliasStore.FileName,
        ShoppingAisleMemory.FileName,
        ShoppingProductStore.FileName,
        BoughtProductStore.FileName,
        CheckedProductStore.FileName,
        PantryStore.FileName,
        StapleStore.FileName,
        BuyingHabitStore.FileName,
        RecipeExtrasStore.FileName,
        SubstituteExperienceStore.FileName,
        CookNowStore.FileName,
        SubstitutePickStore.FileName,
        CookTogetherStore.FileName,
        // What the app added or took out in the last 30 days; meals only as an id (docs/features/history.md).
        DAOlicious.Web.History.HistoryStore.FileName,
        CookedStore.FileName,
        // Guest invitations of the coming meals (token hashes only, docs/features/guests.md).
        Guests.GuestInviteStore.FileName,
        // Accounts: names and public passkey keys only (nothing that signs anyone in).
        AccountStore.FileName,
    ];
}

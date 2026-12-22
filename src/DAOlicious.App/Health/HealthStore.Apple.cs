#if IOS
using DAOlicious.App.Core;
using DAOlicious.Data;
using Foundation;
using HealthKit;
using Microsoft.Extensions.Logging;

namespace DAOlicious.App.Health;

/// <summary>Apple Health (HealthKit): one sample per value, named after the meal and marked with its diary entry.</summary>
/// <param name="log">Where the reason of a failure goes.</param>
internal sealed partial class HealthStore(ILogger<HealthStore> log) : IHealthStore
{
    /// <summary>The values, their unit and where they stand in a meal; the person can allow each one alone.</summary>
    private static readonly (HKQuantityTypeIdentifier Kind, HKUnit Unit, Func<HealthMeal, decimal> Amount)[] Values =
    [
        (HKQuantityTypeIdentifier.DietaryEnergyConsumed, HKUnit.Kilocalorie, meal => meal.EnergyKcal),
        (HKQuantityTypeIdentifier.DietaryProtein, HKUnit.Gram, meal => meal.Protein),
        (HKQuantityTypeIdentifier.DietaryCarbohydrates, HKUnit.Gram, meal => meal.Carbohydrate),
        (HKQuantityTypeIdentifier.DietaryFatTotal, HKUnit.Gram, meal => meal.Fat),
        (HKQuantityTypeIdentifier.DietaryFatSaturated, HKUnit.Gram, meal => meal.Saturates),
        (HKQuantityTypeIdentifier.DietarySugar, HKUnit.Gram, meal => meal.Sugars),
        (HKQuantityTypeIdentifier.DietaryFiber, HKUnit.Gram, meal => meal.Fibre),
        (HKQuantityTypeIdentifier.DietarySodium, HKUnit.FromGramUnit(HKMetricPrefix.Milli), meal => meal.SodiumMg),
    ];

    public static string PROBE = "";
    private readonly HKHealthStore _health = new();

    /// <inheritdoc/>
    public HealthApp App => HKHealthStore.IsHealthDataAvailable ? HealthApp.AppleHealth : HealthApp.None;

    /// <inheritdoc/>
    public async Task<HealthWrite> WriteAsync(HealthMeal meal)
    {
        // Shows the system's sheet only while a value was never asked about.
        using var share = new NSSet([.. Values.Select(value => TypeOf(value.Kind))]);
        var (asked, unasked) = await _health.RequestAuthorizationToShareAsync(share, null);
        if (!asked)
        {
            PROBE = unasked?.ToString() ?? "no error";
            LogFailure(log, "ask", unasked?.LocalizedDescription);
            return HealthWrite.Failed;
        }

        var allowed = Values.Where(value => IsAllowed(TypeOf(value.Kind))).ToList();
        if (allowed.Count == 0)
        {
            return HealthWrite.Refused;
        }

        // What an earlier tap wrote goes first, otherwise the meal would count twice.
        if (await RemoveAsync(meal.EntryId) != HealthWrite.Done)
        {
            return HealthWrite.Failed;
        }

        using var at = (NSDate)meal.At.UtcDateTime;
        var about = new HKMetadata { ExternalUuid = meal.EntryId, FoodType = meal.Name };
        HKObject[] samples = [.. allowed.Select(value => HKQuantitySample.FromType(
            TypeOf(value.Kind), HKQuantity.FromQuantity(value.Unit, (double)value.Amount(meal)), at, at, about))];
        var (saved, unsaved) = await _health.SaveObjectsAsync(samples);
        if (!saved)
        {
            LogFailure(log, "save", unsaved?.LocalizedDescription);
        }

        return saved ? HealthWrite.Done : HealthWrite.Failed;
    }

    /// <inheritdoc/>
    public async Task<HealthWrite> RemoveAsync(string entryId)
    {
        var allowed = Values.Select(value => TypeOf(value.Kind)).Where(IsAllowed).ToList();
        if (allowed.Count == 0)
        {
            return HealthWrite.Refused;
        }

        using var id = new NSString(entryId);
        using var ofEntry = HKQuery.GetPredicateForMetadataKey(HKMetadataKey.ExternalUuid, [id]);
        var removed = true;
        foreach (var type in allowed)
        {
            removed &= await DeleteAsync(type, ofEntry);
        }

        return removed ? HealthWrite.Done : HealthWrite.Failed;
    }

    private static HKQuantityType TypeOf(HKQuantityTypeIdentifier kind) => HKQuantityType.Create(kind)!;

    private bool IsAllowed(HKObjectType type) => _health.GetAuthorizationStatus(type) == HKAuthorizationStatus.SharingAuthorized;

    /// <summary>Deletes the app's own samples of a type; finding none is no failure.</summary>
    /// <param name="type">The value.</param>
    /// <param name="which">Which of its samples.</param>
    private Task<bool> DeleteAsync(HKObjectType type, NSPredicate which)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _health.DeleteObjects(type, which, (deleted, count, error) =>
        {
            var fine = deleted || error is null || error.Code == (nint)(long)HKErrorCode.NoData;
            if (!fine)
            {
                LogFailure(log, "delete", error?.LocalizedDescription);
            }

            _ = done.TrySetResult(fine);
        });
        return done.Task;
    }

    [LoggerMessage(LogLevel.Warning, "Apple Health did not {Step}: {Reason}")]
    private static partial void LogFailure(ILogger log, string step, string? reason);
}
#endif

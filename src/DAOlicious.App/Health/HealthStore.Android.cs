#if ANDROID
using Android.Content;
using Android.Health.Connect;
using Android.Health.Connect.DataTypes;
using Android.Health.Connect.DataTypes.Units;
using Android.OS;
using DAOlicious.App.Core;
using DAOlicious.Data;
using Java.Time;
using AndroidApp = Android.App.Application;

namespace DAOlicious.App.Health;

/// <summary>
/// Health Connect as part of the system, from Android 14 on. Older phones only have it as a separate app
/// with a library of its own; there the row does not show.
/// </summary>
internal sealed class HealthStore : IHealthStore
{
    private const double CaloriesPerKcal = 1000;
    private const double MgPerGram = 1000;

    /// <inheritdoc/>
    public HealthApp App => Connect is null ? HealthApp.None : HealthApp.HealthConnect;

    private static HealthConnectManager? Connect => OperatingSystem.IsAndroidVersionAtLeast(34)
        ? AndroidApp.Context.GetSystemService(Context.HealthconnectService) as HealthConnectManager
        : null;

    /// <inheritdoc/>
    public async Task<HealthWrite> WriteAsync(HealthMeal meal)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(34) || Connect is not { } connect)
        {
            return HealthWrite.Failed;
        }

        if (await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<WriteNutrition>) != PermissionStatus.Granted)
        {
            return HealthWrite.Refused;
        }

        // The same client id replaces the record, so a meal never counts twice.
        using var about = new Metadata.Builder()
            .SetClientRecordId(meal.EntryId)
            .SetClientRecordVersion(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
            .SetRecordingMethod(HealthRecordingMethod.ManualEntry)
            .Build();
        // A record needs a length; a minute is the shortest that shows as a time span everywhere.
        using var start = Instant.OfEpochMilli(meal.At.ToUnixTimeMilliseconds())!;
        using var end = start.PlusSeconds(60)!;
        using var record = new NutritionRecord.Builder(about, start, end)
            .SetMealName(meal.Name)
            .SetEnergy(Energy.FromCalories((double)meal.EnergyKcal * CaloriesPerKcal))
            .SetProtein(Grams(meal.Protein))
            .SetTotalCarbohydrate(Grams(meal.Carbohydrate))
            .SetTotalFat(Grams(meal.Fat))
            .SetSaturatedFat(Grams(meal.Saturates))
            .SetSugar(Grams(meal.Sugars))
            .SetDietaryFiber(Grams(meal.Fibre))
            .SetSodium(Mass.FromGrams((double)meal.SodiumMg / MgPerGram))
            .Build();
        return await RunAsync(answer => connect.InsertRecords([record], AndroidApp.Context.MainExecutor!, answer));
    }

    /// <inheritdoc/>
    public async Task<HealthWrite> RemoveAsync(string entryId)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(34) || Connect is not { } connect)
        {
            return HealthWrite.Failed;
        }

        if (await Permissions.CheckStatusAsync<WriteNutrition>() != PermissionStatus.Granted)
        {
            return HealthWrite.Refused;
        }

        using var type = Java.Lang.Class.FromType(typeof(NutritionRecord));
        using var id = RecordIdFilter.FromClientRecordId(type, entryId);
        return await RunAsync(answer => connect.DeleteRecords([id], AndroidApp.Context.MainExecutor!, answer));
    }

    private static Mass Grams(decimal value) => Mass.FromGrams((double)value);

    private static async Task<HealthWrite> RunAsync(Action<Answer> ask)
    {
        using var answer = new Answer();
        try
        {
            ask(answer);
        }
        catch (Java.Lang.RuntimeException e)
        {
            // Turned off by the device's administrator, or values out of its range.
            _ = Android.Util.Log.Warn(nameof(HealthStore), e, "Health Connect refused the call");
            return HealthWrite.Failed;
        }

        return await answer.Outcome;
    }

    /// <summary>The permission to add nutrition values; nothing is read.</summary>
    private sealed class WriteNutrition : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions => [("android.permission.health.WRITE_NUTRITION", true)];
    }

    private sealed class Answer : Java.Lang.Object, IOutcomeReceiver
    {
        private readonly TaskCompletionSource<HealthWrite> _outcome = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<HealthWrite> Outcome => _outcome.Task;

        public void OnResult(Java.Lang.Object? result) => _outcome.TrySetResult(HealthWrite.Done);

        public void OnError(Java.Lang.Object error) => _outcome.TrySetResult(HealthWrite.Failed);
    }
}
#endif

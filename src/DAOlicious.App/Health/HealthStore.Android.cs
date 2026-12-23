#if ANDROID
using System.Runtime.Versioning;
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
    private readonly SystemHealth? _system = OperatingSystem.IsAndroidVersionAtLeast(34) ? SystemHealth.Find() : null;

    /// <inheritdoc/>
    public HealthApp App => _system is null ? HealthApp.None : HealthApp.HealthConnect;

    /// <inheritdoc/>
    public async Task<(HealthWrite Answer, IReadOnlyList<string> Values)> AskAsync()
    {
        if (_system is null)
        {
            return (HealthWrite.Failed, []);
        }

        var allowed = await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<WriteNutrition>);
        return (allowed == PermissionStatus.Granted ? HealthWrite.Done : HealthWrite.Refused, []);
    }

    /// <inheritdoc/>
    public async Task<HealthWrite> WriteAsync(HealthMeal meal, IReadOnlyList<string> values) =>
        OperatingSystem.IsAndroidVersionAtLeast(34) && _system is { } system ? await system.WriteAsync(meal) : HealthWrite.Failed;

    /// <inheritdoc/>
    public async Task<HealthWrite> RemoveAsync(string entryId, IReadOnlyList<string> values)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(34) && _system is { } system)
        {
            var allowed = await Permissions.CheckStatusAsync<WriteNutrition>();
            return allowed == PermissionStatus.Granted ? await system.RemoveAsync(entryId) : HealthWrite.Refused;
        }

        return HealthWrite.Failed;
    }

    /// <summary>The permission to add nutrition values; nothing is read.</summary>
    private sealed class WriteNutrition : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions => [("android.permission.health.WRITE_NUTRITION", true)];
    }

    /// <summary>The calls to the system's Health Connect.</summary>
    /// <param name="connect">The system's service.</param>
    [SupportedOSPlatform("android34.0")]
    private sealed class SystemHealth(HealthConnectManager connect)
    {
        private const double CaloriesPerKcal = 1000;
        private const double MgPerGram = 1000;

        /// <summary>The service; null on a device that has none.</summary>
        public static SystemHealth? Find() =>
            AndroidApp.Context.GetSystemService(Context.HealthconnectService) is HealthConnectManager connect ? new SystemHealth(connect) : null;

        /// <summary>Writes the meal over what is there for its entry.</summary>
        /// <param name="meal">The meal.</param>
        public async Task<HealthWrite> WriteAsync(HealthMeal meal)
        {
            // The same client id replaces the record, so a meal never counts twice.
            using var about = new Metadata.Builder()
                .SetClientRecordId(meal.EntryId)
                .SetClientRecordVersion(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                .SetRecordingMethod(HealthRecordingMethod.ManualEntry)
                .Build();
            // A record needs a length and must not end in the future: the minute up to the meal's time.
            using var end = Instant.OfEpochMilli(meal.At.ToUnixTimeMilliseconds())!;
            using var start = end.MinusSeconds(60)!;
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

        /// <summary>Deletes what is there for a diary entry.</summary>
        /// <param name="entryId">The diary entry.</param>
        public async Task<HealthWrite> RemoveAsync(string entryId)
        {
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

        private sealed class Answer : Java.Lang.Object, IOutcomeReceiver
        {
            private readonly TaskCompletionSource<HealthWrite> _outcome = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task<HealthWrite> Outcome => _outcome.Task;

            public void OnResult(Java.Lang.Object? result) => _outcome.TrySetResult(HealthWrite.Done);

            public void OnError(Java.Lang.Object error) => _outcome.TrySetResult(HealthWrite.Failed);
        }
    }
}
#endif

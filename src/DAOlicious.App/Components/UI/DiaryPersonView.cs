using DAOlicious.App.Core;
using DAOlicious.Web.Api;
using DAOlicious.Web.Navigation;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.App.Components.UI;

/// <summary>Base of the diary's page and sheets: all of them are about the person their address names.</summary>
public abstract class DiaryPersonView : HouseholdView
{
    /// <summary>The device's clock.</summary>
    [Inject] protected TimeProvider Time { get; set; } = null!;

    /// <summary>Id of the person; the first one whose diary shows when left out.</summary>
    [SupplyParameterFromQuery(Name = "person")] public string? PersonId { get; set; }

    /// <summary>The diaries this account may see; null before the first sync.</summary>
    protected AppDiaryResponse? Diary { get; private set; }

    /// <summary>Whose diary shows; null when there is none to see.</summary>
    protected AppDiaryPerson? Person { get; private set; }

    /// <summary>The device's local time.</summary>
    protected DateTime Now { get; private set; }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        Read();
    }

    /// <inheritdoc/>
    protected override void Read()
    {
        Diary = Household.Data?.Diary();
        Person = Diary?.People.FirstOrDefault(p => p.Id == PersonId) ?? (Diary is { People: [var first, ..] } ? first : null);
        Now = Time.GetLocalNow().DateTime;
    }

    /// <summary>Makes a change for the person and leads back to their diary, which closes the sheet.</summary>
    /// <param name="log">The change, given the device's data and the person's id.</param>
    protected void Log(Action<DeviceData, string> log)
    {
        if (Person is { } person)
        {
            // Not awaited: the entry counts on the device, the sending goes on behind it.
            _ = Household.ChangeAsync(data => log(data, person.Id));
            Navigation.NavigateTo(AppRoutes.For("/diary", person.Id));
        }
    }
}

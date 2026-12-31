using DAOlicious.Domain;
using DAOlicious.Web.Components.Pages;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http.Extensions;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// What was filled in on the person page when a save without script came back with the question
/// "can they eat everything?". It travels in the address, so the answer saves what was filled in
/// and not the defaults. Restrictions are never part of it: with one the question is not asked.
/// </summary>
/// <param name="Person">The person as filled in, on top of the stored one.</param>
/// <param name="InHousehold">The household switch; null when the page did not offer it.</param>
internal sealed record PersonDraft(PersonProfile Person, bool? InHousehold)
{
    private const string OpenKey = "empty";

    /// <summary>Not "name": that key already belongs to the "noted" toast.</summary>
    private const string NameKey = "typed";

    private const string HouseholdKey = "household";
    private const string MildKey = "mild";
    private const string NotLearnedKey = "notLearned";

    private static readonly string[] Choices = ["ageGroup", "appetite", "listScore"];
    private static readonly string[] WordLists = ["dislikes", "tolerated"];

    /// <summary>The person page again, with the question open and <paramref name="form"/> filled in.</summary>
    public static string AskAgainUrl(IFormCollection form)
    {
        var id = form["id"].ToString();
        var query = new QueryBuilder { { OpenKey, "1" }, { NameKey, form["name"].ToString() } };
        if (ProfileEndpoints.IsChecked(form, "householdShown"))
        {
            query.Add(HouseholdKey, Flag(ProfileEndpoints.IsChecked(form, HouseholdKey)));
        }

        if (ProfileEndpoints.IsChecked(form, "mildShown"))
        {
            query.Add(MildKey, Flag(ProfileEndpoints.IsChecked(form, MildKey)));
        }

        foreach (var key in Choices.Where(k => !string.IsNullOrEmpty(form[k])))
        {
            query.Add(key, form[key].ToString());
        }

        foreach (var key in WordLists)
        {
            query.Add(key, ProfileEndpoints.Words(form, key));
        }

        if (TasteBubble.TakenBackIn(form[TasteBubble.ShownField], form[TasteBubble.Field]) is { } takenBack)
        {
            query.Add(NotLearnedKey, [.. takenBack, ""]); // the empty one says that the page showed some
        }

        if (id.Length > 0)
        {
            query.Add(PersonSettings.WelcomeKey, "1"); // a stored person is only asked on their welcome page
        }

        if (ProfileEndpoints.IsChecked(form, PersonSettings.TodayKey))
        {
            query.Add(PersonSettings.TodayKey, "1");
            query.Add("returnUrl", ProfileEndpoints.SafeReturnUrl(form["returnUrl"].ToString()));
        }

        return $"/profile/person/{(id.Length > 0 ? Uri.EscapeDataString(id) : "new")}{query.ToQueryString()}";
    }

    /// <summary>The draft in the address, or null when the question is not open.</summary>
    public static PersonDraft? Read(IQueryCollection? query, PersonProfile? stored)
    {
        if (query is null || query[OpenKey] != "1")
        {
            return null;
        }

        var person = stored ?? new PersonProfile("", "", IntoleranceSettings.Unrestricted);
        return new PersonDraft(
            person with
            {
                Name = query[NameKey].ToString(),
                Settings = person.Settings with
                {
                    HistamineActive = false,
                    LactoseActive = false,
                    Diet = Diet.Omnivore,
                    Avoid = FoodTraits.None,
                    NotTolerated = null,
                    Tolerated = ProfileEndpoints.Words(query["tolerated"]),
                },
                Dislikes = ProfileEndpoints.Words(query["dislikes"]),
                NotLearned = query.ContainsKey(NotLearnedKey)
                    ? TasteRule.Clean(query[NotLearnedKey].OfType<string>(), TasteRule.MaxNotLearned)
                    : person.NotLearned,
                AgeGroup = ProfileEndpoints.ParseEnum<AgeGroup>(query["ageGroup"]) ?? person.AgeGroup,
                Appetite = ProfileEndpoints.ParseEnum<Appetite>(query["appetite"]) ?? person.Appetite,
                ListScore = ProfileEndpoints.ParseEnum<ListScore>(query["listScore"]) ?? person.ListScore,
                Mild = On(query, MildKey) ?? person.Mild,
            },
            On(query, HouseholdKey));
    }

    private static string Flag(bool on) => on ? "1" : "0";

    private static bool? On(IQueryCollection query, string key) => query.ContainsKey(key) ? query[key] == "1" : null;
}

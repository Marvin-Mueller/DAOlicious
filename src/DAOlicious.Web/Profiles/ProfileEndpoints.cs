using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Household;
using DAOlicious.Web.Pwa;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// Plain HTTP endpoints for choosing and editing profiles (static SSR, no interactivity).
/// Form posts are antiforgery-validated by <c>UseAntiforgery()</c>.
/// </summary>
public static class ProfileEndpoints
{
    /// <summary>The settings page that lists the groups besides the household.</summary>
    public const string GroupsPath = "/profile/groups";

    /// <summary>Maps the profile routes.</summary>
    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        // Today's selection: tap a person (toggle), a group, or everyone. Stored in a cookie
        // until the next morning, then the default group applies again.
        _ = app.MapGet("/for/choose", (
            HttpContext ctx, AudienceResolver audiences, string? person, string? group, string? all, string? guests, string? returnUrl) =>
        {
            if (FromAnotherSite(ctx.Request))
            {
                return Results.LocalRedirect(SafeReturnUrl(returnUrl));
            }

            // A guest more says nothing about the people: they still follow the plan.
            if (person is not null || group is not null || all is not null)
            {
                Remember(ctx, audiences, NextKey(audiences, audiences.Resolve(ctx), person, group, all));
            }

            if (guests is not null)
            {
                RememberGuests(ctx, audiences, AudienceResolver.NextGuests(AudienceResolver.GuestsOf(ctx), guests));
            }

            return Results.LocalRedirect(SafeReturnUrl(returnUrl));
        });

        // The people stepper beside the ingredients (PortionsEditor): the count itself instead of
        // "one more", so quick taps saved in the background (ADR 0089) end on the last one shown.
        _ = app.MapPost("/for/guests", (HttpContext ctx, IFormCollection form, AudienceResolver audiences) =>
        {
            var known = int.TryParse(form["guests"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var count)
                && count <= Portions.MaxGuests;
            if (known)
            {
                RememberGuests(ctx, audiences, count);
            }

            return InstantResults.Done(ctx.Request, known, Results.LocalRedirect(SafeReturnUrl(form["returnUrl"].ToString())));
        });

        // Older links (single profile id or "alle").
        _ = app.MapGet("/profile/choose", (HttpContext ctx, AudienceResolver audiences, string? id, string? returnUrl) =>
        {
            if (!FromAnotherSite(ctx.Request))
            {
                Remember(ctx, audiences, audiences.Resolve(id).Key);
            }

            return Results.LocalRedirect(SafeReturnUrl(returnUrl));
        });

        _ = app.MapPost("/groups/save", (IFormCollection form, GroupStore groups, ProfileStore people, Household.HouseholdFolder household) =>
        {
            // Only existing people count; a group without members would silently mean "default".
            var known = people.GetAll().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var members = form["member"].Where(m => m is not null && known.Contains(m)).Select(m => m!).ToList();
            if (members.Count == 0)
            {
                // Back to the same card: the warning is shown there and the typed name is kept.
                var key = string.IsNullOrEmpty(form["id"]) ? "new" : form["id"].ToString();
                return Results.LocalRedirect(
                    $"/profile/group/{Uri.EscapeDataString(key)}?empty=1&name={Uri.EscapeDataString(form["name"].ToString())}");
            }

            // Back to where the group is listed: the household heads the overview, the others
            // have the page "Gruppen".
            CookingGroup saved;
            lock (household.Gate)
            {
                // Only people unticked here leave the household. Making another group the default changes who is
                // chosen every day, but nobody said that the others no longer count for "everyone" (ADR 0006).
                var unticked = groups.Default is { } home && home.Id == form["id"].ToString() ? home.MemberIds.Except(members).ToList() : [];
                saved = groups.Save(form["id"].ToString(), form["name"].ToString(), members, IsChecked(form, "isDefault"));
                if (saved.IsDefault)
                {
                    // Same meaning as the switch on the person page: whoever joins or leaves the household
                    // here keeps that answer when this group is deleted one day.
                    members.ForEach(id => people.SetVisitor(id, visitor: false));
                    unticked.ForEach(id => people.SetVisitor(id, visitor: true));
                }
            }

            return Results.LocalRedirect(saved.IsDefault ? "/profile?group=1" : GroupsPath + "?saved=1");
        });

        _ = app.MapPost("/groups/delete", (IFormCollection form, GroupStore groups) =>
        {
            var wasDefault = groups.Find(form["id"].ToString())?.IsDefault ?? false;
            _ = groups.Delete(form["id"].ToString());
            return Results.LocalRedirect(wasDefault ? "/profile" : GroupsPath);
        });

        _ = app.MapPost("/profile/save", (
            HttpContext ctx, IFormCollection form, ProfileStore store, GroupStore groups, AudienceResolver audiences,
            Household.HouseholdFolder household) =>
        {
            var diet = Enum.TryParse<Diet>(form["diet"].ToString(), out var parsed) && Enum.IsDefined(parsed) ? parsed : Diet.Omnivore;
            var avoid = AvoidedTraits(form);
            var settings = new IntoleranceSettings(
                HistamineActive: IsChecked(form, "histamine"),
                LactoseActive: LowFodmapLactose(form),
                AssumeFresh: IsChecked(form, "assumeFresh"),
                AvoidUncertainHistamine: IsChecked(form, "avoidUncertain"),
                AvoidLowLactose: IsChecked(form, "avoidLowLactose"),
                Diet: diet,
                Avoid: avoid,
                // The switch is only shown for pescetarian and vegetarian (CSS :has), but the
                // browser still posts it when hidden: store it only where it applies.
                AllowAnimalRennet: (diet is Diet.Pescetarian or Diet.Vegetarian) && IsChecked(form, "allowRennet"))
            {
                // Own experience per ingredient, cleaned like dislikes; none is not written at all.
                Tolerated = NoneAsNull(Words(form, "tolerated")),
                ToleratedUpTo = ParseUpTo(form["toleratedUpTo"], form["upToWord"], form["upToGrams"]),
                NotTolerated = NoneAsNull(Words(form, "notTolerated")),
                SmallAmountsFine = Switches(form, avoid, Components.UI.TraitText.Dosable, Components.UI.SmallAmountFields.Field),
                TracesToo = Switches(form, avoid, Components.UI.TraitText.Traceable, Components.UI.TraceFields.Field),
                CookedFine = Switches(form, avoid, Components.UI.TraitText.HeatLabile, Components.UI.CookedFineFields.Field),
            };
            if (IsChecked(form, Components.Pages.PersonSettings.AskedKey)
                && !IsChecked(form, Components.Pages.PersonSettings.UnrestrictedKey)
                && !settings.HasRestrictions())
            {
                return Results.LocalRedirect(PersonDraft.AskAgainUrl(form));
            }

            // Person and household membership change in one step under the household's gate
            // (ADR 0027), so nobody sees a new person whose household switch is not applied yet.
            PersonProfile saved;
            lock (household.Gate)
            {
                var isNew = store.Find(form["id"].ToString()) is null;
                saved = store.Save(
                    form["id"].ToString(), form["name"].ToString(), ToleratedAmounts.Keep(settings, settings.ToleratedUpTo),
                    Words(form, "dislikes"), ParseEnum<ListScore>(form["listScore"]), ParseEnum<AgeGroup>(form["ageGroup"]),
                    // "Mag es mild" (absent in older forms: the stored value stays).
                    IsChecked(form, "mildShown") ? IsChecked(form, "mild") : null,
                    ParseEnum<Appetite>(form["appetite"]),
                    Recipes.TasteBubble.TakenBackIn(form[Recipes.TasteBubble.ShownField], form[Recipes.TasteBubble.Field]));
                // The household switch on the person page (absent in older forms: membership stays).
                if (IsChecked(form, "householdShown"))
                {
                    SetInHousehold(store, groups, saved.Id, IsChecked(form, "household"), isNew);
                }
            }

            // Added from the "Today for" sheet: they eat along, and the reader goes on where they were.
            if (!IsChecked(form, Components.Pages.PersonSettings.TodayKey))
            {
                return Results.LocalRedirect("/profile?saved=1");
            }

            JoinToday(ctx, audiences, saved.Id);
            return Results.LocalRedirect(SafeReturnUrl(form["returnUrl"].ToString()));
        });

        _ = app.MapPost("/profile/delete", (
            IFormCollection form, ProfileStore store, Accounts.AccountStore accounts, Diary.DiaryStore diary, PersonPhotoStore photos,
            Recipes.SubstitutePickStore picks, Planning.DishVoteStore votes, Household.HouseholdFolder household, History.HistoryStore history,
            Recipes.CookedStore cooked, TimeProvider time, HttpContext context) =>
            Results.LocalRedirect(PersonRemoval.Delete(
                form["id"].ToString(), context.RequestServices.CurrentHousehold().Id, household, store, accounts, diary, photos, picks, votes, history, cooked, time.GetUtcNow())
                ? "/profile?deleted=1"
                : "/profile"));

        return app;
    }

    /// <summary>
    /// Puts a person into the household or out of it. Only a real change sets the mark: people outside the
    /// default group from before it existed still count for "everyone", and saving an allergy must not end
    /// that (ADR 0006).
    /// </summary>
    internal static void SetInHousehold(ProfileStore store, GroupStore groups, string id, bool member, bool isNew)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(groups);
        var everybody = store.GetAll();
        if (isNew || member != groups.InHousehold(id, everybody))
        {
            store.SetVisitor(id, !groups.SetInHousehold(id, member, everybody));
        }
    }

    /// <summary>The person eats along today.</summary>
    internal static void JoinToday(HttpContext ctx, AudienceResolver audiences, string id)
    {
        ArgumentNullException.ThrowIfNull(audiences);
        var party = audiences.Resolve(ctx);
        if (!party.Includes(id))
        {
            Remember(ctx, audiences, audiences.Toggle(party, id));
        }
    }

    /// <summary>
    /// "Tolerated up to" amounts (docs/features/personal-thresholds.md): posted as <c>grams:word</c>, or by the
    /// person page's steppers as <paramref name="words"/> and <paramref name="grams"/> in the same order, where an
    /// empty or zero amount means "in any amount" and larger ones are capped at <see cref="ToleratedAmounts.MaxGrams"/>.
    /// Malformed ones are dropped. <see cref="ToleratedAmounts.Keep"/> later keeps only words still ticked.
    /// </summary>
    internal static Dictionary<string, int>? ParseUpTo(StringValues values, StringValues words = default, StringValues grams = default)
    {
        var amounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values)
        {
            var colon = value?.IndexOf(':', StringComparison.Ordinal) ?? -1;
            if (colon > 0
                && int.TryParse(value.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out var g)
                && value![(colon + 1)..].Trim() is { Length: > 0 } word)
            {
                amounts[word] = g;
            }
        }

        for (var i = 0; i < words.Count && i < grams.Count; i++)
        {
            if (words[i]?.Trim() is not { Length: > 0 } word)
            {
                continue;
            }

            if (int.TryParse(grams[i], NumberStyles.None, CultureInfo.InvariantCulture, out var g) && g > 0)
            {
                amounts[word] = Math.Min(g, ToleratedAmounts.MaxGrams);
            }
            else
            {
                _ = amounts.Remove(word); // emptied: tolerated in any amount
            }
        }

        return amounts.Count == 0 ? null : amounts;
    }

    /// <summary>A choice of the person form (list score; age group, docs/features/kids.md) by its
    /// name; absent, unknown or numeric = keep the stored one.</summary>
    internal static T? ParseEnum<T>(string? value)
        where T : struct, Enum =>
        Enum.TryParse<T>(value, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, out _) ? parsed : null;

    /// <summary>
    /// Whether another website's link or form sent the browser here: such a request opens the page but
    /// changes no choice. Browsers without the header and typed addresses count as this site.
    /// </summary>
    private static bool FromAnotherSite(HttpRequest request) =>
        request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    /// <summary>The selection after one tap: a person toggles, a group or "alle" replaces.</summary>
    private static string NextKey(AudienceResolver audiences, ActiveAudience current, string? person, string? group, string? all) =>
        (string.IsNullOrEmpty(person), string.IsNullOrEmpty(group), all is null) switch
        {
            (false, _, _) => audiences.Toggle(current, person),
            (true, false, _) => audiences.Resolve(group).Key,
            (true, true, false) => AudienceResolver.AllKey,
            _ => current.Key,
        };

    /// <summary>Sets who eats today on this device.</summary>
    internal static void Remember(HttpContext ctx, AudienceResolver audiences, string key) =>
        ctx.Response.Cookies.Append(AudienceResolver.CookieName, key, CookieFor(ctx, audiences));

    /// <summary>Sets today's number of guests on this device.</summary>
    internal static void RememberGuests(HttpContext ctx, AudienceResolver audiences, int count) =>
        ctx.Response.Cookies.Append(
            AudienceResolver.GuestCookieName, count.ToString(CultureInfo.InvariantCulture), CookieFor(ctx, audiences));

    /// <summary>Today's choice lives until the nightly reset, like the selection itself.</summary>
    private static CookieOptions CookieFor(HttpContext ctx, AudienceResolver audiences) => new()
    {
        HttpOnly = true,
        IsEssential = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        Expires = audiences.NextReset(),
    };

    private static IReadOnlyList<string>? NoneAsNull(IReadOnlyList<string> words) => words.Count == 0 ? null : words;

    /// <summary>A guest states the two big switches, allergies with "traces too", and diet; finer details stay at the defaults.</summary>
    internal static IntoleranceSettings GuestSettings(IFormCollection form)
    {
        var avoid = AvoidedTraits(form);
        return IntoleranceSettings.Default with
        {
            HistamineActive = IsChecked(form, "histamine"),
            LactoseActive = LowFodmapLactose(form),
            Diet = Enum.TryParse<Diet>(form["diet"].ToString(), out var diet) && Enum.IsDefined(diet) ? diet : Diet.Omnivore,
            Avoid = avoid,
            TracesToo = Switches(form, avoid, Components.UI.TraitText.Traceable, Components.UI.TraceFields.Field),
        };
    }

    /// <summary>
    /// The ticked chips. The "low FODMAP" shortcut (TraitFields) counts only when it was just
    /// switched: on adds all five FODMAP traits, off removes them. With script the chips are
    /// already in step and the shortcut never looks switched; this is the no-script path.
    /// </summary>
    private static FoodTraits AvoidedTraits(IFormCollection form) =>
        LowFodmapSwitch(form) switch
        {
            true => ParseTraits(form["avoid"]) | Fodmap.Traits,
            false => ParseTraits(form["avoid"]) & ~Fodmap.Traits,
            null => ParseTraits(form["avoid"]),
        };

    /// <summary>The lactose switch; switching "low FODMAP" on turns it on too (the sixth group).</summary>
    private static bool LowFodmapLactose(IFormCollection form) =>
        IsChecked(form, "lactose") || LowFodmapSwitch(form) == true;

    /// <summary>true when the shortcut was switched on with this post, false when off, otherwise null.</summary>
    private static bool? LowFodmapSwitch(IFormCollection form) =>
        (IsChecked(form, "lowFodmap"), IsChecked(form, "lowFodmapWas")) switch
        {
            (true, false) => true,
            (false, true) => false,
            _ => null,
        };

    /// <summary>
    /// Ticked traits. Only those offered as chips count: unknown names (old forms) and traits
    /// that come from a diet only (meat, honey, rennet) are ignored.
    /// </summary>
    internal static FoodTraits ParseTraits(IEnumerable<string?> names) =>
        names.Aggregate(FoodTraits.None, (all, name) =>
            Enum.TryParse<FoodTraits>(name, out var t) && Enum.IsDefined(t) && (TraitText.Selectable & t) == t ? all | t : all);

    /// <summary>
    /// The ticked chips plus whatever is still in the field (one value each; a typed or pasted
    /// "Oliven, Koriander" is split as well), cleaned like before.
    /// </summary>
    internal static IReadOnlyList<string> Words(IFormCollection form, string field) => Words(form[field]);

    internal static IReadOnlyList<string> Words(StringValues values) =>
        TasteRule.Clean(string.Join('\n', values.Select(v => v ?? "")));

    internal static bool IsChecked(IFormCollection form, string name) =>
        string.Equals(form[name].ToString(), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The per-trait switches under the allergy chips ("small amounts", "traces too"). Hidden
    /// switches are posted too: keep one only for a trait the person avoids.
    /// </summary>
    private static FoodTraits Switches(IFormCollection form, FoodTraits avoid, IEnumerable<FoodTraits> traits, Func<FoodTraits, string> field) =>
        traits.Where(t => avoid.HasFlag(t) && IsChecked(form, field(t))).Aggregate(FoodTraits.None, (all, t) => all | t);

    /// <summary>
    /// Only local, rooted paths ("/…", not "//…") are allowed as redirect target. A tour
    /// link (<c>?tour=…&amp;new=1</c>) loses its tour query unless <paramref name="keepTour"/>:
    /// forms render the page's own address as return URL, and a form posted during a tour
    /// would otherwise start that tour again from its first step (js/tour.js).
    /// </summary>
    internal static string SafeReturnUrl(string? returnUrl, bool keepTour = false)
    {
        var safe = !string.IsNullOrEmpty(returnUrl)
            && returnUrl.StartsWith('/', StringComparison.Ordinal)
            && !returnUrl.StartsWith("//", StringComparison.Ordinal)
            && !returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            && !returnUrl.Any(char.IsControl);
        var target = safe ? returnUrl! : "/";
        return keepTour ? target : WithoutTour(target);
    }

    private static readonly string[] TourKeys = ["tour", "new"];

    private static string WithoutTour(string url)
    {
        var hash = url.IndexOf('#', StringComparison.Ordinal);
        var fragment = hash < 0 ? "" : url[hash..];
        var path = hash < 0 ? url : url[..hash];
        var q = path.IndexOf('?', StringComparison.Ordinal);
        if (q < 0)
        {
            return url;
        }

        var kept = path[(q + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !TourKeys.Contains(p.Split('=', 2)[0], StringComparer.OrdinalIgnoreCase))
            .ToList();
        return path[..q] + (kept.Count > 0 ? "?" + string.Join('&', kept) : "") + fragment;
    }
}

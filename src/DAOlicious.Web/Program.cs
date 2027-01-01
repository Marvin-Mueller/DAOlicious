using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using DAOlicious.Web.Components;
using DAOlicious.Web.Cookbooks;
using DAOlicious.Web.Diary;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Guests;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Localization;
using DAOlicious.Web.News;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Reminders;
using DAOlicious.Web.Roadmap;
using DAOlicious.Web.Security;
using DAOlicious.Web.Shopping;

// Composition root only: each area registers its services and maps its endpoints in its own
// *Setup.cs; the middleware order stays here because it spans the areas.
var builder = WebApplication.CreateBuilder(args);
var data = DataLocations.From(builder.Configuration);
var audienceZone = AudienceZone.Find(builder.Configuration["Daolicious:TimeZone"]);

_ = builder.Services
    .AddRecipes(data.DbPath, audienceZone, builder.Configuration)
    .AddPeople(data, audienceZone)
    // Accounts with passkeys (ADR 0015): the global account index in the data root (ADR 0036).
    .AddAccounts(data.Home.PathOf(AccountStore.FileName), builder.Environment.IsDevelopment(), data.Home.Gate)
    .AddNativeAppIdentity(builder.Configuration)
    .AddShopping(builder.Configuration, data.DataDir, audienceZone)
    .AddRoadmap(builder.Configuration)
    .AddPlanning()
    .AddCookbook()
    .AddImports(builder.Configuration, data.DbConfigPath, audienceZone)
    .AddAgentDemo(builder.Configuration)
    .AddAccessGate(builder.Configuration, builder.Environment.IsDevelopment());
_ = builder.AddOperations(data);
_ = builder.Services
    // The daily reminder as web push (ADR 0049), active once the VAPID secret is set.
    .AddReminders(builder.Configuration)
    .AddWebUi()
    // HSTS for one year with subdomains (UseHsts below, outside development).
    .AddSecurityHeaders();

var app = builder.Build();

// Machine commands (e.g. "invite" when nobody can sign in any more) instead of the web app.
if (AccountCommands.TryRun(args, app.Services.GetRequiredService<AccountStore>(), Console.Out,
        app.Configuration["FLY_APP_NAME"] is { Length: > 0 } flyApp ? $"{flyApp}.fly.dev" : null))
{
    return;
}

_ = app.CleanUpExpired();

// The watchdog's probe: before everything else, so it is no page view and wakes nothing.
_ = app.UseAliveProbe();
// Behind Fly's proxy: https from X-Forwarded-Proto, so redirects and cookies say https.
_ = app.UseProxyScheme();
// Server time per page area and use per route for /ops/status (first, so it covers the whole pipeline).
_ = app.UseRequestTimings();
// nosniff, no framing, referrer and permissions policy, enforced CSP on every response.
_ = app.UseSecurityHeaders();
if (!app.Environment.IsDevelopment())
{
    _ = app.UseExceptionHandler("/Error", createScopeForErrors: true);
    _ = app.UseHsts();
}

// Health endpoint for Fly.io: the access gate lets it through without credentials.
// Answers only "Healthy"/"Unhealthy", no details.
_ = app.MapHealthChecks("/healthz");

_ = app.UseAccessGate();
_ = app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
_ = app.UseBareStatusCodesForShare();
// A guest's link says whose household it is, before anything asks for that household's stores.
_ = app.UseGuestHousehold();
_ = app.UseHttpsRedirection();
_ = app.UseUiLanguage();
_ = app.UseNewsBaseline();
_ = app.UseAntiforgery();
_ = app.UseJourneyTaking();
// Which areas the household uses, by day (docs/features/feature-areas.md).
_ = app.UseAreaUse();
// The data stamp on every page (ADR 0089): after the access gate, so it is the household's own.
_ = app.UseDataStamp();
// Taps sent again from a device's outbox run once (ADR 0089).
_ = app.UseInstantReplays();

// CSS, scripts and fonts are open: the sign-in page needs them, they hold no data.
_ = app.MapStaticAssets().AllowAnonymous();
_ = app.UseRecipeImages();
SpeechFiles.Use(app);
_ = app.UseMarketLogos();

_ = app.MapAppShell();
_ = app.MapPeopleArea();
_ = app.MapShoppingArea();
_ = app.MapPlanningArea();
_ = app.MapCookbookEndpoints();
app.MapDiaryEndpoints();
app.MapRecipeArea();
app.MapDraftEndpoints();
app.MapMenuEndpoints();
_ = app.MapScanEndpoints();
_ = app.MapHistoryEndpoints();
_ = app.MapLinkPreview();
_ = app.MapImportActivity();
app.MapAccountEndpoints();
// Verdict API for the browser extension, and the native app's API.
app.MapVerdictApi();
app.MapAppApi();
_ = app.MapNativeAppIdentity();
_ = app.MapOperationsArea();
app.MapReminderEndpoints();

app.Run();

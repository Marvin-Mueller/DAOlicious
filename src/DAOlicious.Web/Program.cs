using System.Text.Json.Serialization;
using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Components;
using DAOlicious.Web.Diary;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Health;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.News;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Reminders;
using DAOlicious.Web.Roadmap;
using DAOlicious.Web.Security;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// DAOlicious: register IRecipeQuery via SQLite
// ---------------------------------------------------------------------------
var dbRelPath = builder.Configuration["Daolicious:DbPath"] ?? "data/recipes.db";
// Path relative to the repository root (two levels above bin/Debug/net11.0)
var dbAbsPath = Path.IsPathRooted(dbRelPath)
    ? dbRelPath
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", dbRelPath));

// The shared recipe DB of every household (ADR 0036 decision 5), with commands and own photos.
// Products checked in the shop (ADR 0032) live in the same database, written only by the ingest.
// A household with a DB of its own (the agent's demo household, ADR 0038) reads that one, so
// each of these resolves per request like the household's stores.
_ = builder.Services.AddSingleton(new SharedRecipes(
    dbAbsPath, Path.Combine(Path.GetDirectoryName(dbAbsPath)!, RecipePhotoStore.FolderName)));
// With the household's substitute experience and its picks per recipe: every reader picks the same substitute;
// with its own version of a recipe as the text every reader shows.
_ = builder.Services.AddTransient<IRecipeQuery>(sp => new RankedRecipeQuery(new OwnVersionRecipeQuery(sp.CurrentRecipes().Query), sp.CurrentHousehold().SubstituteExperience, sp.CurrentHousehold().SubstitutePicks));
_ = builder.Services.AddTransient(sp => sp.CurrentRecipes().Products);
_ = builder.Services.AddTransient(sp => sp.CurrentRecipes().StorageRules);
_ = builder.Services.AddTransient(sp => sp.CurrentRecipes().Commands);
_ = builder.Services.AddTransient(sp => sp.CurrentRecipes().Photos);
// The same instance answers "check ingredient"; a replaced recipe query (tests) brings none.
_ = builder.Services.AddTransient<IIngredientCatalog>(sp =>
    sp.GetRequiredService<IRecipeQuery>() as IIngredientCatalog ?? NoIngredientCatalog.Instance);

// ---------------------------------------------------------------------------
// DAOlicious: person profiles (intolerance settings per person) in a JSON file
// next to the DB. Verdicts are evaluated per profile at runtime.
// ---------------------------------------------------------------------------
var profilesPath = builder.Configuration["Daolicious:ProfilesPath"];
profilesPath = string.IsNullOrWhiteSpace(profilesPath)
    ? Path.Combine(Path.GetDirectoryName(dbAbsPath)!, "profiles.json")
    : profilesPath;
// The household's folder (next to the profiles) with the one lock its stores share (ADR 0027).
// Its stores resolve per request through the household registry (ADR 0036): pages and
// endpoints inject the store types as before, each one is the request's household's.
var household = new HouseholdFolder(Path.GetDirectoryName(Path.GetFullPath(profilesPath))!);
_ = builder.Services.AddSingleton(TimeProvider.System);
// Today's choice resets at night in this zone; per request like the stores it reads.
var audienceZone = AudienceZone.Find(builder.Configuration["Daolicious:TimeZone"]);
// Drafts from photos, PDFs, text and posts (ADR 0011): household one's in folders next to the
// DB, read by the Python ingest; further households keep theirs in their folder.
_ = builder.Services.AddHouseholds(
    household,
    Path.GetFileName(profilesPath),
    Path.Combine(Path.GetDirectoryName(dbAbsPath)!, HouseholdStores.DraftsFolderName),
    audienceZone);
var groupsPath = household.PathOf(HouseholdStores.GroupsFileName);
_ = builder.Services.AddTransient(sp => new AudienceResolver(
    sp.GetRequiredService<ProfileStore>(),
    sp.GetRequiredService<GroupStore>(),
    sp.GetRequiredService<TimeProvider>(),
    audienceZone));
_ = builder.Services.AddSingleton(sp => new DAOlicious.Web.Recipes.SeasonMonth(
    sp.GetRequiredService<TimeProvider>(), audienceZone, builder.Configuration));
_ = builder.Services.AddSingleton<DAOlicious.Web.Recipes.ISeasonMonth>(sp => sp.GetRequiredService<DAOlicious.Web.Recipes.SeasonMonth>());

// Accounts with passkeys (ADR 0015): the global account index in the data root (ADR 0036).
var accountsPath = household.PathOf(AccountStore.FileName);
_ = builder.Services.AddAccounts(accountsPath, builder.Environment.IsDevelopment(), household.Gate);
_ = builder.Services.AddScoped<OwnEntryDepartment>();
_ = builder.Services.AddSingleton<PythonMarketLoader>();
_ = builder.Services.AddSingleton<IMarketLoader>(sp => new ThrottledMarketLoader(
    sp.GetRequiredService<PythonMarketLoader>(), sp.GetRequiredService<TimeProvider>()));

// Roadmap page: backlog and open pull requests of the public repository, read
// anonymously and cached (ADR 0022). Never on the rating path.
var roadmapOptions = new RoadmapOptions();
builder.Configuration.GetSection("Daolicious:Roadmap").Bind(roadmapOptions);
_ = builder.Services.AddSingleton(roadmapOptions);
_ = builder.Services.AddHttpClient(RoadmapSource.ClientName, c =>
{
    c.Timeout = TimeSpan.FromSeconds(5);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("DAOlicious-roadmap");
    c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
});
_ = builder.Services.AddSingleton<RoadmapSource>();

// Recipe commands, trash and photos; what the household adds to recipes (favourites, notes,
// tags) is its RecipeExtrasStore, outside recipes.db, so re-rating keeps it (ADR 0012).
_ = builder.Services.AddTransient<RecipeTrash>();
_ = builder.Services.AddTransient<DAOlicious.Web.Guests.GuestHost>();
_ = builder.Services.AddTransient<DAOlicious.Web.Guests.VoteGuests>();

// ---------------------------------------------------------------------------
// DAOlicious: register recipe importer (on-demand ingest, delegates to Python)
// ---------------------------------------------------------------------------
_ = builder.Services
    .Configure<RecipeImportOptions>(opts =>
    {
        // Mirror DbPath so the importer uses the same DB as IRecipeQuery.
        opts.DbPath = dbRelPath;

        // Allow full override via Daolicious:Ingest section in appsettings.
        builder.Configuration.GetSection("Daolicious:Ingest").Bind(opts);
    })
    .AddScoped<IRecipeImporter, PythonRecipeImporter>();

// Without a Claude key the app hides the draft sources (photos, PDFs, text and posts).
// DAOLICIOUS_LLM_FIXTURE: a fixed answer for end-to-end tests (scripts/e2e.sh), no request leaves.
_ = builder.Services.AddSingleton(new DraftReading(
    !string.IsNullOrWhiteSpace(builder.Configuration["ANTHROPIC_API_KEY"])
    || !string.IsNullOrWhiteSpace(builder.Configuration["DAOLICIOUS_LLM_FIXTURE"])));

// Imports run in the background, one at a time: pages and the API only
// enqueue a job and show its progress instead of blocking the request.
_ = builder.Services.AddSingleton(TimeProvider.System);
// Jobs import for the household of the request that started them (ADR 0036).
// A background import reports back to the device that started it, if it has reminders on.
_ = builder.Services.AddSingleton(sp => new ImportJobScheduler(
    sp.GetRequiredService<TimeProvider>(), () => sp.GetService<IHttpContextAccessor>()?.HttpContext is { } ctx ? sp.CurrentHousehold().Id : null,
    () => sp.GetService<IHttpContextAccessor>()?.HttpContext is { } ctx
        && ctx.Request.Cookies[DAOlicious.Web.Reminders.ReminderEndpoints.CookieName] is { Length: > 0 } subscription
            ? new PushTarget(subscription, $"{ctx.Request.Scheme}://{ctx.Request.Host}")
            : null));
_ = builder.Services.AddSingleton<IImportJobScheduler>(sp => sp.GetRequiredService<ImportJobScheduler>());
_ = builder.Services.AddHostedService<ImportJobWorker>();
// After an update: re-rate recipes rated with older rules (from stored lines, no fetching).
_ = builder.Services.AddHostedService<ReevaluateOnStartup>();
// The agent's demo household (ADR 0038 stage 2): rebuilt after every start, production only.
_ = builder.Services.Configure<AgentDemoOptions>(builder.Configuration.GetSection("Daolicious:AgentDemo"));
_ = builder.Services.AddHostedService<AgentDemoHousehold>();

// ---------------------------------------------------------------------------
// DAOlicious: Verdict API options — set token via User Secrets or
// appsettings.Development.json; never commit a real value here.
// ---------------------------------------------------------------------------
_ = builder.Services.Configure<ApiTokenOptions>(
    builder.Configuration.GetSection("Daolicious:Api"));

// The Verdict API also accepts the site password (Basic auth), so the browser
// extension can talk to the hosted instance without a second secret.
_ = builder.Services.Configure<SitePasswordOptions>(
    builder.Configuration.GetSection("Daolicious:Auth"))
    .PostConfigure<SitePasswordOptions>(o => o.IsDevelopment = builder.Environment.IsDevelopment());

// Brakes password guessing on the site gate and the Verdict API (429 after repeated failures).
_ = builder.Services.AddSingleton<LoginThrottle>();
// Daily cap of the iPhone image Shortcut's drafts per share key (ADR 0081).
_ = builder.Services.AddSingleton<ShareImageQuota>();

// ---------------------------------------------------------------------------
// DAOlicious: persist Data Protection keys (antiforgery) when a folder is
// configured, so forms keep working after the hosted machine restarts.
// ---------------------------------------------------------------------------
var keysPath = builder.Configuration["Daolicious:DataProtectionKeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
{
    _ = builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

// ---------------------------------------------------------------------------
// DAOlicious: health check for Fly.io and the post-deploy smoke test.
// ---------------------------------------------------------------------------
_ = builder.Services.AddHealthChecks()
    .AddCheck("database", new DatabaseHealthCheck(dbAbsPath))
    .AddCheck("schema", new SchemaHealthCheck(dbAbsPath));

// ---------------------------------------------------------------------------
// DAOlicious: operations. Errors go to a journal on the data volume that the
// scheduled ops check reads via /ops/status; production logs are JSON lines.
// ---------------------------------------------------------------------------
var opsPaths = new OpsPaths(
    dbAbsPath,
    profilesPath,
    groupsPath,
    Path.Combine(Path.GetDirectoryName(dbAbsPath)!, "recipe-images"),
    builder.Configuration["DAOLICIOUS_VERSION"] is { Length: > 0 } version ? version : "dev",
    DateTimeOffset.UtcNow);
var errorJournal = new ErrorJournal(opsPaths.ErrorJournalPath, TimeProvider.System);
_ = builder.Services.AddSingleton(opsPaths);
_ = builder.Services.AddSingleton(errorJournal);
_ = builder.Services.AddSingleton<RequestTimings>();
_ = builder.Services.AddSingleton(new UsageCounters(opsPaths.UsageCountsPath, TimeProvider.System));
_ = builder.Services.AddSingleton(new FeedbackStore(Path.Combine(opsPaths.DataDir, "ops"), TimeProvider.System));
_ = builder.Services.AddSingleton<ILoggerProvider>(sp => new ErrorJournalLoggerProvider(sp.GetRequiredService<ErrorJournal>()));
if (!builder.Environment.IsDevelopment())
{
    _ = builder.Logging.AddJsonConsole(o =>
    {
        o.UseUtcTimestamp = true;
        o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    });
}

// The daily reminder as web push (ADR 0049), active once the VAPID secret is set.
_ = builder.Services.AddReminders(builder.Configuration);

// ---------------------------------------------------------------------------
// Razor Components (Static SSR)
// ---------------------------------------------------------------------------
_ = builder.Services.AddRazorComponents();

// UI texts in the reader's language (cookie or browser), see docs/adr/0008-multilingual-ui.md.
_ = builder.Services.AddUiTexts();
// Write ä, ñ, ß … as they are instead of &#xFC; entities (smaller, readable HTML in every language).
_ = builder.Services.AddWebEncoders(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

// ---------------------------------------------------------------------------
// JSON options: serialize enums as string names for the Minimal API
// ---------------------------------------------------------------------------
_ = builder.Services.ConfigureHttpJsonOptions(opts =>
    opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// HSTS for one year with subdomains (UseHsts below, outside development).
_ = builder.Services.AddSecurityHeaders();

var app = builder.Build();

// Machine commands (e.g. "invite" when nobody can sign in any more) instead of the web app.
if (AccountCommands.TryRun(args, app.Services.GetRequiredService<AccountStore>(), Console.Out,
        app.Configuration["FLY_APP_NAME"] is { Length: > 0 } flyApp ? $"{flyApp}.fly.dev" : null))
{
    return;
}

// Recipes deleted more than a week ago go for good (ADR 0013); also after every delete.
try
{
    _ = app.Services.GetRequiredService<RecipeTrash>().Purge();
}
catch (Microsoft.Data.Sqlite.SqliteException)
{
    // No DB yet or locked by an import: the next delete purges.
}

// Guests whose meal is over go for good (docs/features/guests.md); also whenever the week plan is shown.
var homeHousehold = app.Services.GetRequiredService<HouseholdRegistry>().Home;
GuestHost.Sweep(homeHousehold.GuestInvites, homeHousehold.People, app.Services.GetRequiredService<AudienceResolver>().Today());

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

// Health endpoint for Fly.io: SitePasswordMiddleware lets it through without
// credentials. Answers only "Healthy"/"Unhealthy", no details.
_ = app.MapHealthChecks("/healthz");

// ---------------------------------------------------------------------------
// DAOlicious: access gate for the hosted instance: passkey sign-in (ADR 0015) or
// the site password (HTTP Basic auth). No-op when Daolicious:Auth:Password is
// empty (local dev).
// ---------------------------------------------------------------------------
_ = app.UseAuthentication();
_ = app.UseMiddleware<DAOlicious.Web.Household.UnknownHouseholdMiddleware>();
var sitePassword = new SitePasswordOptions();
app.Configuration.GetSection("Daolicious:Auth").Bind(sitePassword);
sitePassword.IsDevelopment = app.Environment.IsDevelopment();
// Automated checks from the cloud with the household's agent key (ADR 0038), read-only.
_ = app.UseMiddleware<AgentAccessMiddleware>();
_ = app.UseMiddleware<SitePasswordMiddleware>(sitePassword);
_ = app.UseAuthorization();

_ = app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
_ = app.UseBareStatusCodesForShare();
_ = app.UseHttpsRedirection();

_ = app.UseUiLanguage();
_ = app.UseNewsBaseline();
_ = app.UseAntiforgery();

// CSS, scripts and fonts are open: the sign-in page needs them, they hold no data.
_ = app.MapStaticAssets().AllowAnonymous();

// ---------------------------------------------------------------------------
// DAOlicious: serve downloaded recipe images from a folder next to the DB
// (data/recipe-images), under the /recipe-images request path. The ingest
// pipeline writes the files here; runtime only reads them.
// ---------------------------------------------------------------------------
var imagesAbsPath = opsPaths.ImagesPath;
_ = Directory.CreateDirectory(imagesAbsPath);
_ = app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(imagesAbsPath),
    RequestPath = "/recipe-images",
});

_ = app.MapRazorComponents<App>();

// "Today for" selection, profile and group editing (plain form posts).
app.MapProfileEndpoints();
app.MapThemeEndpoints();
app.MapLanguageEndpoints();
app.MapAppManifest();
app.MapNewsEndpoints();
app.MapFirstSetupEndpoints();
app.MapFeatureAreaEndpoints();
app.MapShoppingEndpoints();
app.MapShoppingPriceEndpoints();
app.MapPantryEndpoints();
app.MapProductEndpoints();
app.MapMealPlanEndpoints();
app.MapVoteEndpoints();
app.MapGuestEndpoints();
app.MapDiaryEndpoints();
app.MapShoppingShareEndpoints();
app.MapShoppingLiveEndpoints();
app.MapMarketEndpoints();
app.MapRecipeEndpoints();
app.MapRecipeVariantEndpoints();
app.MapRecipeFilterCounts();
app.MapSubstituteWorked();
app.MapSubstitutePick();
app.MapDraftEndpoints();
app.MapMenuEndpoints();
app.MapAccountEndpoints();

// Verdict API — extension/browser-facing endpoints.
app.MapVerdictApi();
app.MapAppApi();

// Machine-readable status and backups for the scheduled ops check.
app.MapOpsEndpoints();
app.MapReminderEndpoints();
app.MapDataExportEndpoints();
app.MapDataRestoreEndpoints();
app.MapFeedbackEndpoints();

app.Run();

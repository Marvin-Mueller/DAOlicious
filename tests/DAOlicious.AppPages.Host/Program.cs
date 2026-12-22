using DAOlicious.AppPages.Host;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var texts = Texts.For(UiLanguage.German);
builder.Services.AddSingleton(texts);
builder.Services.AddSingleton(DeviceMeasures.For(texts, MeasureSystem.Metric));
builder.Services.AddSingleton<ISeasonMonth, December>();
builder.Services.AddScoped<SamplePlan>();

await using var app = builder.Build();
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(AppFiles.WebRoot) });
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(AppFiles.DemoPhotos), RequestPath = "/recipe-images" });
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/healthz", () => "ok");
app.MapRazorComponents<Document>().AddInteractiveServerRenderMode();
await app.RunAsync();

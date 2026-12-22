using DAOlicious.AppPages.Host;
using DAOlicious.Web.Localization;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddSingleton(Texts.For(UiLanguage.German));

await using var app = builder.Build();
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(AppFiles.WebRoot) });
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/healthz", () => "ok");
app.MapRazorComponents<Document>().AddInteractiveServerRenderMode();
await app.RunAsync();

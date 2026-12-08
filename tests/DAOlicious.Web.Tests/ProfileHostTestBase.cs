using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Shared host for endpoint tests around people and groups: a temporary folder with
/// <c>profiles.json</c> (the default person plus a lactose-only one), a fake recipe query
/// with shakshuka (defining tomato, Red for the default person) and a client that does not
/// follow redirects. Deletes the folder afterwards.
/// </summary>
public abstract class ProfileHostTestBase : IDisposable
{
    /// <summary>Recipe ids for batch calls: shakshuka only.</summary>
    protected static readonly string[] ShakshukaIds = [TestData.ValidId];

    /// <summary>Sets up the folder, the people and the host.</summary>
    protected ProfileHostTestBase()
    {
        Dir = Path.Combine(Path.GetTempPath(), "dao-profile-host-" + Guid.NewGuid().ToString("N"));
        People = new ProfileStore(Path.Combine(Dir, "profiles.json"));
        LactoseOnly = People.Save(null, "Nur Laktose", new IntoleranceSettings(false, true, true));
        Query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Red, ["Tomate"]));
        Factory = new ProfileTestFactory(Query, People);
        Client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <summary>Temporary folder next to the profiles (groups, other stores).</summary>
    protected string Dir { get; }

    /// <summary>The fake recipe DB.</summary>
    private protected FakeRecipeQuery Query { get; } = new();

    /// <summary>The people of the household.</summary>
    protected ProfileStore People { get; }

    /// <summary>A person sensitive to lactose only.</summary>
    protected PersonProfile LactoseOnly { get; }

    /// <summary>The test host.</summary>
    private protected ProfileTestFactory Factory { get; }

    /// <summary>Client of the host; redirects are not followed.</summary>
    protected HttpClient Client { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Disposes the host and deletes the folder.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        Client.Dispose();
        Factory.Dispose();
        if (Directory.Exists(Dir))
        {
            Directory.Delete(Dir, recursive: true);
        }
    }
}

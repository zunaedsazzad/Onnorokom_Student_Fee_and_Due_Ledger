namespace FeeLedger.IntegrationTests.Fixtures;

/// <summary>
/// Base class for API scenario tests: every test starts from an empty database, empty Redis and
/// the default clock, with a fresh <see cref="HttpClient"/>.
/// </summary>
[Collection(ApiTestGroup.Name)]
public abstract class ApiTestBase(ApiFactory factory) : IAsyncLifetime
{
    protected ApiFactory Factory { get; } = factory;

    protected HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Factory.ResetAsync();
        Client = Factory.CreateClient();
    }

    public Task DisposeAsync()
    {
        Client.Dispose();
        return Task.CompletedTask;
    }
}

using Microsoft.AspNetCore.Mvc.Testing;

namespace Sankrav.Retail.Integration.Tests;

public abstract class PublisherTestHost(PostgreSqlTestFixture fixture) : IAsyncLifetime
{
    private readonly ApiWebApplicationFactory _host = new(fixture, runtimeIdentityOutsideRequests: true);
    private readonly DirectoryInfo _files = Directory.CreateTempSubdirectory();
    private protected PublisherStub Publisher { get; } = new();

    public ValueTask InitializeAsync() => _host.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        await _host.DisposeAsync();
        Publisher.Dispose();
        _files.Delete(true);
        GC.SuppressFinalize(this);
    }

    protected WebApplicationFactory<Program> CreateSut() => Publisher.CreateHost(_host, _files);
}

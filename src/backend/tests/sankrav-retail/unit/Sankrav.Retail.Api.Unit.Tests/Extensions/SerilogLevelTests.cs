using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Infrastructure.Extensions;
using Serilog.Core;
using Serilog.Events;

namespace Sankrav.Retail.Api.Unit.Tests.Extensions;

public sealed class SerilogLevelTests
{
    [Theory]
    [InlineData("Npgsql.Command")]
    [InlineData("System.Net.Http.HttpClient.OtlpTraceExporter.ClientHandler")]
    public async Task RoutineTrafficIsDropped_AndItsWarningsAreKept(string category)
    {
        var levels = await LevelsWrittenAsync(category);

        Assert.Equal([LogEventLevel.Warning], levels);
    }

    [Fact]
    public async Task ApplicationInformationIsKept()
    {
        var levels = await LevelsWrittenAsync("Sankrav.Retail.Application.Example");

        Assert.Equal([LogEventLevel.Information, LogEventLevel.Warning], levels);
    }

    /// <summary>The levels that reach a sink after the category logs one information event and one warning.</summary>
    private static async Task<LogEventLevel[]> LevelsWrittenAsync(string category)
    {
        var sink = new CapturingSink();
        await using var host = CreateSut(sink);
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(category);

#pragma warning disable CA1848 // The category varies, so a generated logger method adds nothing here.
        logger.LogInformation("Routine event.");
        logger.LogWarning("Event that needs attention.");
#pragma warning restore CA1848

        return [.. sink.Levels];
    }

    private static WebApplication CreateSut(ILogEventSink sink)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Observability:Logging:MinimumLevel"] = "Information",
            // Nothing listens here: the exporters must not reach a real collector from a unit test.
            ["Observability:NewRelic:OtlpEndpoint"] = "http://127.0.0.1:9",
            ["Observability:NewRelic:ApiKey"] = "unit-test",
            ["Observability:NewRelic:ServiceVersion"] = "unit-test",
            ["Observability:NewRelic:Environment"] = "unit-test",
        });
        builder.Services.AddObservabilityOptions(builder.Configuration);
        builder.Services.AddSingleton(sink);
        builder.AddSankravRetailSerilog();
        return builder.Build();
    }

    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEventLevel> Levels { get; } = new();

        public void Emit(LogEvent logEvent) => Levels.Enqueue(logEvent.Level);
    }
}

using System.Xml.Linq;
using Sankrav.Retail.Shared.Web.Logging;
using Sankrav.Retail.Shared.Web.PublicErrors;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.SafeDiagnosticsConsumerRegressionTests;

public sealed partial class SafeDiagnosticsConsumerRegressionTests
{
    [Fact]
    public void BothApis_ResolveTheSharedErrorAndDiagnosticTypes()
    {
        var shared = typeof(SafeErrorFactory).Assembly;
        foreach (var host in Hosts(maskPii: true))
        {
            using (host)
            {
                var factory = host.Services.GetRequiredService<ISafeErrorFactory>();
                var writer = host.Services.GetRequiredService<ISafeDiagnosticWriter>();
                output.WriteLine($"{host.Name}: {factory.GetType().FullName}, {writer.GetType().FullName} from {shared.GetName().Name}");
                Assert.Same(shared, factory.GetType().Assembly);
                Assert.Same(shared, writer.GetType().Assembly);
            }
        }
    }

    [Fact]
    public void SharedWeb_HasNoApplicationLayerDependency()
    {
        var shared = typeof(SafeErrorFactory).Assembly;
        var references = shared.GetReferencedAssemblies().Select(name => name.Name!).ToArray();
        output.WriteLine($"{shared.GetName().Name} references: {string.Join(", ", references.Order(StringComparer.Ordinal))}");
        Assert.DoesNotContain(references, name => name.StartsWith("Sankrav Retail.", StringComparison.Ordinal));

        var project = XDocument.Load(Path.Combine(
            HostProbes.Root, "src/backend/shared/Sankrav.Retail.Shared.Web/Sankrav.Retail.Shared.Web.csproj"));
        Assert.Empty(project.Descendants("ProjectReference"));
    }
}

using System.Runtime.CompilerServices;

namespace Sankrav.Retail.Admin.Integration.Tests;

internal static class TestHostModuleInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OTEL_SDK_DISABLED")))
        {
            Environment.SetEnvironmentVariable("OTEL_SDK_DISABLED", "true");
        }
    }
}

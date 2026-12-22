using System.Runtime.CompilerServices;

namespace Sankrav.Retail.Integration.Tests;

internal static class TestHostModuleInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        SetIfUnset("DOTNET_ENVIRONMENT", "Development");
        SetIfUnset("ASPNETCORE_ENVIRONMENT", "Development");
        SetIfUnset("OTEL_SDK_DISABLED", "true");
    }

    private static void SetIfUnset(string name, string value)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }
}

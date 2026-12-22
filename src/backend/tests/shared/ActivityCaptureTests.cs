namespace Sankrav.Retail.Tests.Observability;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ActivityCaptureTests
{
    public const string Name = "Licensing activity capture";
}

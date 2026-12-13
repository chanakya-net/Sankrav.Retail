namespace Sankrav.Retail.Infrastructure.Options;

public sealed class LicensingEnforcementOptions
{
    public const string Section = "Licensing";

    public bool EnforcementEnabled { get; init; }
}

namespace Sankrav.Retail.Admin.Infrastructure.Data.Records;

internal sealed class DevelopmentGatewayControlRecord
{
    public string ProviderOrderReference { get; set; } = null!;
    public string Outcome { get; set; } = null!;
    public DateTimeOffset? CaptureAt { get; set; }
}

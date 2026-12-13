using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Policies;

namespace Sankrav.Retail.Application.Features.Shops.GstFilingProfile;

public sealed record GstFilingProfileInForce(
    int Revision,
    DateOnly EffectiveFrom,
    GstFilingFrequency FilingFrequency,
    AggregateTurnoverBand TurnoverBand);

public interface IGstFilingProfileReader
{
    Task<GstFilingProfileInForce?> InForceOnAsync(
        Guid shopId,
        DateOnly businessDate,
        CancellationToken ct = default);

    Task<GstFilingProfileHistory> HistoryAsync(
        Guid shopId,
        CancellationToken ct = default);
}

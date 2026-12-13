using ErrorOr;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

public interface ICoverageReplacementStore
{
    Task<ErrorOr<CoverageReplacementV1>> OwnerAsync(Guid account, Guid shop, Guid replacement, CancellationToken ct);
    Task<ErrorOr<CoverageReplacementV1>> ScheduleAsync(
        Guid account,
        Guid term,
        Guid actor,
        ScheduleCoverageReplacementV1 command,
        CancellationToken ct);
    Task<ErrorOr<CoverageReplacementV1>> RecoverAsync(Guid account, Guid term, Guid actor, Guid key, CancellationToken ct);
    Task<ErrorOr<CoverageReplacementPreviewV1>> ReadAsync(Guid account, Guid term, int page, CancellationToken ct);
}

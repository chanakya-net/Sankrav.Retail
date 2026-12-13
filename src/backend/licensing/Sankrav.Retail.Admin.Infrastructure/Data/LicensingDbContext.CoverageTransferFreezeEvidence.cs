using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("coverage_transfer_freeze_evidence", "public")]
    internal static string? CoverageTransferFreezeEvidenceValue(
        Guid? argument0) => throw new InvalidOperationException("Use only in database queries.");

    // PostgreSQL void has no CLR materializer. Test it for NULL on the server so the existing function executes once.
    internal IQueryable<bool> CoverageTransferFreezeEvidence(
        Guid? argument0) =>
        FromExpression(
            SingleValueQuery
        .Select(() => CoverageTransferFreezeEvidenceValue(argument0) == null));
}

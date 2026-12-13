using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("replacement_outgoing_released", "public")]
    internal static bool? ReplacementOutgoingReleasedValue(
        Guid? argument0,
        DateTimeOffset? argument1) => throw new InvalidOperationException("Use only in database queries.");

    internal IQueryable<ReplacementOutgoingReleasedResult> ReplacementOutgoingReleased(
        Guid? argument0,
        DateTimeOffset? argument1) =>
        FromExpression(
            SingleValueQuery
        .Select(
            () => new ReplacementOutgoingReleasedResult
            {
                Value = ReplacementOutgoingReleasedValue(argument0, argument1)
            }));
}

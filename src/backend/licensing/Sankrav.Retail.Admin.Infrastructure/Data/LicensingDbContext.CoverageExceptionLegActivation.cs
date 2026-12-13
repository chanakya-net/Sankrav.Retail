using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("coverage_exception_leg_activation", "public")]
    internal static string? CoverageExceptionLegActivationValue(
        Guid? argument0,
        string? argument1,
        DateTimeOffset? argument2) => throw new InvalidOperationException("Use only in database queries.");
}

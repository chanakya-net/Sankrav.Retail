using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("due_transfer_applications", "public")]
    internal IQueryable<DueTransferApplicationsResult> DueTransferApplications(
        DateTimeOffset? argument0) => FromExpression(() => DueTransferApplications(argument0));
}

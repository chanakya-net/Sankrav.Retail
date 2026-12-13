using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    [DbFunction("due_notice_email_candidates", "public")]
    internal IQueryable<DueNoticeEmailCandidatesResult> DueNoticeEmailCandidates(
        DateTimeOffset? argument0,
        DateTimeOffset? argument1,
        int? argument2) => FromExpression(() => DueNoticeEmailCandidates(argument0, argument1, argument2));
}

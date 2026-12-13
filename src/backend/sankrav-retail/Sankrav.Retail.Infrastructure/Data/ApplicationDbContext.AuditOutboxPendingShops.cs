using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

#pragma warning disable CA1506 // Keep entity mappings on the same EF context.
public partial class ApplicationDbContext
#pragma warning restore CA1506
{

    [DbFunction("audit_outbox_pending_shops", "public")]
    internal IQueryable<AuditOutboxPendingShopsResult> AuditOutboxPendingShops(
        Guid? argument0) => FromExpression(() => AuditOutboxPendingShops(argument0));
}

using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Infrastructure.Data.Audit;

namespace Sankrav.Retail.Infrastructure.Services.Audit;

internal sealed class IdentityAuditManifestProvider : IAuditManifestProvider
{
    public void Configure(AuditManifestBuilder builder)
    {
        builder.NotAudited<IdentityAuditOutboxEntry>("Global identity audit outbox queue; never audits itself.");
    }
}

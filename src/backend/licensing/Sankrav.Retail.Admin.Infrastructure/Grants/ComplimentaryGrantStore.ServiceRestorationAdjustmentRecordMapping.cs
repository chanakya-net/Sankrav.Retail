using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Grants;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace Sankrav.Retail.Admin.Infrastructure.Grants;

internal sealed partial class ComplimentaryGrantStore
{

    private static ServiceRestorationAdjustmentRecord CreateServiceRestorationAdjustmentRecordForLinkAdjustment(
        StoredComplimentaryGrant grant,
        Guid order) =>
        new ServiceRestorationAdjustmentRecord
        {

            AccountId = grant.AccountId,
            OrderId = order,
            GrantId = grant.GrantId,
            PaidTermId = grant.PaidTermId,
        };
}

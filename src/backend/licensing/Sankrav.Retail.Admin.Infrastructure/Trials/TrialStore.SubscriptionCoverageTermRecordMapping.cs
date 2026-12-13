using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Trials;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Sankrav.Retail.Admin.Infrastructure.Trials;

internal sealed partial class TrialStore
{

    private static SubscriptionCoverageTermRecord CreateSubscriptionCoverageTermRecordForInsertTrial(
        TrialHistory trial) =>
        new SubscriptionCoverageTermRecord
        {

            TermId = trial.TermId,
            AccountId = trial.AccountId,
            Mode = "Independent",
            Capacity = 1,
            StartsAt = trial.StartsAt,
            EndsAt = trial.EndsAt,
        };
}

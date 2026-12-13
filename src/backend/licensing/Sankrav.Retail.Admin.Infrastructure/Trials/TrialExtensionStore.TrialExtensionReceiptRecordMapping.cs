using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Grants;
using Sankrav.Retail.Admin.Application.Trials;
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

namespace Sankrav.Retail.Admin.Infrastructure.Trials;

internal sealed partial class TrialExtensionStore
{

    private static TrialExtensionReceiptRecord CreateTrialExtensionReceiptRecordForSave(
        TrialExtensionResultV1 item,
        TrialExtensionReceipt receipt) =>
        new TrialExtensionReceiptRecord
        {

            ExtensionId = item.ExtensionId,
            AccountId = item.AccountId,
            ShopId = item.ShopId,
            OperationKey = item.OperationKey,
            AdminId = receipt.AdminId,
            SessionId = receipt.SessionId,
            ShopName = item.ShopName,
            Reason = item.Reason,
            ReviewReference = item.ReviewReference,
            PayloadDigest = receipt.PayloadDigest,
            SourceHash = item.SourceHash,
            ExpectedVersion = item.CurrentVersion,
            AccountTrialCapReached = item.AccountTrialCapReached,
        };
}

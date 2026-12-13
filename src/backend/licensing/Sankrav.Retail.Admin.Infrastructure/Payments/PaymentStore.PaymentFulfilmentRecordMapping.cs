using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Domain.Policies;
using Sankrav.Retail.Admin.Domain.ValueObjects;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Entitlements;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Payments;

internal sealed partial class PaymentStore
{

    private static PaymentFulfilmentRecord CreatePaymentFulfilmentRecordForSavePaidTerm(
        PaymentFulfilment f,
        PaidTerm term) =>
        new PaymentFulfilmentRecord
        {

            AccountId = f.AccountId,
            OrderId = f.OrderId,
            AttemptId = f.Attempt?.AttemptId,
            ManualReceiptId = f.ManualReceiptId,
            TermId = term.TermId,
            PolicyVersion = PaymentFulfilmentPolicy.Version,
            FulfilledAt = f.At,
            PredecessorTermId = f.Renewal?.PredecessorTermId,
            PaymentEffectiveAt = f.Renewal?.PaymentEffectiveAt,
            GraceDaysIncluded = f.Renewal?.GraceDaysIncluded,
            RenewalPolicyVersion = (f.Renewal is null ? null : RenewalPolicy.Version),
            PlanSwitchAt = (f.PlanSwitch is null ? null : (DateTimeOffset?)term.StartsAt),
        };
}

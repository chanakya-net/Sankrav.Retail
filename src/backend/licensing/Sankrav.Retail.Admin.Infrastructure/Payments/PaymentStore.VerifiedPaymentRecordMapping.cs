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

    private static VerifiedPaymentRecord CreateVerifiedPaymentRecordForRecordVerified(
        StoredPaymentAttempt attempt,
        PaymentObservation p,
        DateTimeOffset at) =>
        new VerifiedPaymentRecord
        {

            AttemptId = attempt.AttemptId,
            AccountId = attempt.AccountId,
            OrderId = attempt.OrderId,
            ProviderId = p.Pin.ProviderId,
            ProviderAccountId = p.Pin.ProviderAccountId,
            Environment = p.Pin.Environment,
            ConfigurationVersion = p.Pin.ConfigurationVersion,
            ProviderPaymentReference = p.ProviderPaymentReference!,
            AmountPaise = p.AmountPaise,
            Currency = p.Currency,
            CapturedAt = p.CapturedAt ?? at,
            VerifiedAt = at,
            CaptureTimeBasis = (p.CapturedAt is null ? "ObservedAtVerification" : "ProviderCapture"),
        };
}

using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Payments.Razorpay;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Payments;

internal sealed partial class PaymentProviderRoutingStore
{

    private static PaymentProviderSelectionRecord CreatePaymentProviderSelectionRecordForSaveBootstrap(
        PaymentProviderSelection bootstrap,
        String pin,
        TimeProvider clock) =>
        new PaymentProviderSelectionRecord
        {

            Revision = 1,
            ProfileId = bootstrap.ProfileId!,
            Pin = pin,
            Provenance = "DeploymentConfiguration",
            Reason = "Legacy configuration bootstrap",
            SelectedAt = clock.GetUtcNow(),
        };
}

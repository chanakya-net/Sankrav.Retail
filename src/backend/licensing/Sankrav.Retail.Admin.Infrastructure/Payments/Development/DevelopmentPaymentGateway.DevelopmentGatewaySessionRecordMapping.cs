using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Payments.Development;

internal sealed partial class DevelopmentPaymentGateway
{

    private DevelopmentGatewaySessionRecord CreateDevelopmentGatewaySessionRecordForCreateCheckout(
        String reference,
        CheckoutRequest request) =>
        new DevelopmentGatewaySessionRecord
        {

            ProviderOrderReference = reference,
            AccountId = request.AccountId,
            AttemptId = request.AttemptId,
            OrderId = request.OrderId,
            AmountPaise = request.AmountPaise,
            Currency = request.Currency,
            CreatedAt = Now(),
            ProviderAccountId = Pin.ProviderAccountId,
            Environment = Pin.Environment,
            ConfigurationVersion = Pin.ConfigurationVersion,
        };
}

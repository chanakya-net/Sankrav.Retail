using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Expiry;
using Sankrav.Retail.Application.Features.Sales.Services;
using Sankrav.Retail.Application.Features.Sales.Services.Pricing;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.Sales.Commands.RecordSale;

/// <summary>Validates a sale's lines, authorizes their expiry decisions and prices them.</summary>
public sealed class SaleLinePricer(
    ISaleLineValidator saleLineValidator,
    SaleExpiryGuard expiryGuard,
    ISalePricingCalculator salePricingCalculator,
    IShopRepository shopRepository)
{
    internal sealed record ValidatedSaleItems(
        IReadOnlyList<ValidatedSaleLine> ValidatedLines,
        IReadOnlyList<SaleExpiryDecision> ExpiryDecisions,
        Dictionary<Guid, Item> ItemById);

    internal async Task<ErrorOr<ValidatedSaleItems>> ValidateLinesAndExpiryAsync(
        RecordSaleCommand command,
        DateOnly businessDate,
        SalesGstMode mode,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        var validationResultOrError = await saleLineValidator.ValidateLinesAsync(
            command.ShopId, command.Items, warnings, cancellationToken, mode: mode);
        if (validationResultOrError.IsError)
        {
            return validationResultOrError.Errors;
        }

        var validatedLines = validationResultOrError.Value.Lines;
        var hsnCheck = SaleLineHsn.CheckClientAgrees(validatedLines, mode);
        if (hsnCheck.IsError)
        {
            return hsnCheck.Errors;
        }

        var changedRates = SaleLineGstRate.ChangedLines(validatedLines, mode);
        if (changedRates.Count > 0
            && !SaleLineGstRate.MayChange(
                await shopRepository.GetActiveRoleAsync(command.ActorUserId, command.ShopId, cancellationToken)))
        {
            return Errors.Sale.GstRateChangeNotAllowed.WithAffectedLines(changedRates);
        }

        var expiryAuthorization = await expiryGuard.AuthorizeAsync(
            command.ShopId,
            command.ActorUserId,
            businessDate,
            validatedLines,
            command.ExpiryApprovals,
            cancellationToken);
        if (expiryAuthorization.IsError)
        {
            return expiryAuthorization.Errors;
        }

        var itemById = validatedLines
            .Where(l => l.Item is not null)
            .Select(l => l.Item!)
            .DistinctBy(i => i.Id)
            .ToDictionary(i => i.Id);
        return new ValidatedSaleItems(validatedLines, expiryAuthorization.Value, itemById);
    }

    internal async Task<ErrorOr<SalePricingCalculationResult>> PriceLinesAsync(
        RecordSaleCommand command,
        DateTimeOffset soldAt,
        IReadOnlyList<ValidatedSaleLine> validatedLines,
        InstantDiscount effectiveSaleDiscount,
        SalesGstMode mode,
        CancellationToken cancellationToken)
    {
        var pricingRequest = RecordSaleLineMapping.BuildPricingRequest(
            command.ShopId,
            soldAt,
            validatedLines,
            effectiveSaleDiscount,
            mode);
        return await salePricingCalculator.CalculateAsync(pricingRequest, cancellationToken);
    }
}

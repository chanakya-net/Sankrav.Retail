using ErrorOr;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Sales.Services.Returns;

public sealed record SaleReturnValidationRequest(
    Guid ActorUserId,
    Guid ShopId,
    Guid SaleId,
    decimal? DueReductionOverrideAmount,
    string? DueOverrideReason,
    IReadOnlyList<SaleReturnValidationLineRequest> Items, DateTimeOffset? RestorationAt = null,
    ShopLicenceLease? Licence = null);

public sealed record SaleReturnValidationLineRequest(
    Guid SaleItemId,
    decimal Quantity,
    SaleLineType LineType,
    SaleReturnCondition? Condition,
    decimal? ApprovedRefundAmount,
    string? Notes);

public sealed record SaleReturnValidationResult(
    User Actor,
    Shop Shop,
    ShopMembership Membership,
    Sale Sale,
    IReadOnlyList<SaleReturn> ActiveReturns,
    IReadOnlyList<ValidatedSaleReturnLine> Lines,
    SaleReturnCalculationResult Calculation,
    IReadOnlyDictionary<Guid, decimal>? DueAllocations = null);

public sealed record ValidatedSaleReturnLine(
    SaleReturnValidationLineRequest Request,
    SaleItem SaleItem,
    InventoryBatch? Batch,
    decimal ReturnedQuantity,
    decimal ReturnableQuantity, Sankrav.Retail.Application.Features.Expiry.RestorationDisposition? Disposition = null);

public interface ISaleReturnValidator
{
    Task<ErrorOr<SaleReturnValidationResult>> ValidateAsync(
        SaleReturnValidationRequest request,
        CancellationToken cancellationToken);
}

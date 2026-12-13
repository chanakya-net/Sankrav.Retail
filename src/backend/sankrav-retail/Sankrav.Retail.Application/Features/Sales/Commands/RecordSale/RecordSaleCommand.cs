using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Expiry;
using Sankrav.Retail.Application.Features.Customers.Services;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.Sales.Commands.RecordSale;

public sealed partial record RecordSaleCommand(
    SessionClaims Session,
    string IdempotencyKey,
    Guid? CustomerId,
    string? CustomerName,
    string? CustomerPhone,
    PaymentMethod PaymentMethod,
    decimal PaidAmount,
    decimal DueAmount,
    IReadOnlyList<RecordSaleItemCommand> Items,
    InstantDiscount? SaleDiscount = null,
    decimal CreditNoteAppliedAmount = 0m,
    IReadOnlyList<CreditNoteRedemptionCommand>? CreditNoteRedemptions = null,
    bool CreditNoteCustomerMismatchConfirmed = false,
    string? PlaceOfSupplyStateCode = null,
    CreditOverrideRequest? CreditOverride = null,
    TillPostingContext? Till = null,
    IReadOnlyList<TenderLine>? TenderLines = null,
    IReadOnlyList<ExpiryApprovalRequest>? ExpiryApprovals = null,
    int? ExpectedTaxProfileRevision = null)
{
    public Guid ActorUserId => Session.UserId;
    public Guid ShopId => Session.ActiveShopId.GetValueOrDefault();
}

public sealed record RecordSaleItemCommand(
    string Barcode,
    string BatchNumber,
    string ItemName,
    decimal Quantity,
    decimal CostPrice,
    decimal SalesPrice,
    decimal Mrp,
    decimal TaxRatePercent,
    bool IsPriceIncludingTax,
    Guid InventoryBatchId,
    InstantDiscount? ItemDiscount = null,
    string? ClientLineKey = null,
    string? HsnCode = null,
    SaleLineType LineType = SaleLineType.Goods,
    Guid? ServiceId = null)
{
    public bool IsGoodsLine => LineType == SaleLineType.Goods;
    public bool IsServiceLine => LineType == SaleLineType.Service;
}

public record CreditNoteRedemptionCommand(
    string Code,
    decimal Amount);

public sealed record RecordSaleCreditNoteRedemptionCommand(
    string Code,
    decimal Amount) : CreditNoteRedemptionCommand(Code, Amount);

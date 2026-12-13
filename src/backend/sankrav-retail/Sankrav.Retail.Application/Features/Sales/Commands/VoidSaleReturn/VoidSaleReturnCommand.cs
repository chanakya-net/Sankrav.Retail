using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Domain.ValueObjects;
namespace Sankrav.Retail.Application.Features.Sales.Commands.VoidSaleReturn;

public sealed record VoidSaleReturnCommand(
    Guid ActorUserId,
    Guid ShopId,
    Guid SaleReturnId,
    string Reason, string? OperationKey = null, TillPostingContext? Till = null, TillSettlementEvidence? SettlementEvidence = null);

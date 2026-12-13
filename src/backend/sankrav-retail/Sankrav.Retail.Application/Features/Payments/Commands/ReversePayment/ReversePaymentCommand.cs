using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Domain.ValueObjects;
namespace Sankrav.Retail.Application.Features.Payments.Commands.ReversePayment;

public sealed record ReversePaymentCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid ReceiptId,
    string Reason,
    string OperationKey, TillPostingContext? Till = null, TillSettlementEvidence? SettlementEvidence = null);

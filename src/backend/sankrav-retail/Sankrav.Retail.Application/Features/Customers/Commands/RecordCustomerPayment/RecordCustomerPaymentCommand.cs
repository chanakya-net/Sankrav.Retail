using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Application.Features.Payments.DTOs;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Customers.Commands.RecordCustomerPayment;

/// <param name="OperationKey">Durable identity of this payment; a retry with the same key replays it.</param>
/// <param name="Method">How the money moved; absent means it was not recorded (never assumed cash).</param>
/// <param name="Allocations">Invoices this payment settles; whatever is left stays unallocated credit.</param>
public sealed record RecordCustomerPaymentCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid CustomerId,
    decimal Amount,
    DateOnly PaymentDate,
    string? Notes,
    string OperationKey,
    ReceiptTenderMethod? Method = null,
    Guid? BankAccountId = null,
    string? ExternalReference = null,
    IReadOnlyList<PaymentAllocationRequest>? Allocations = null,
    TillPostingContext? Till = null);

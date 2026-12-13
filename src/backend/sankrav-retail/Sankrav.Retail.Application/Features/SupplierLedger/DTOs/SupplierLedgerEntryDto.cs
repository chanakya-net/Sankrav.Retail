using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.SupplierLedger.DTOs;

public sealed record SupplierLedgerEntryDto(
    Guid Id,
    Guid SupplierId,
    SupplierLedgerEntryType EntryType,
    decimal Amount,
    DateOnly EntryDate,
    string? Notes,
    Guid? ReceiptId = null,
    Guid? SupplierReturnId = null);

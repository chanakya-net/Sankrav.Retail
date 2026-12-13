using Sankrav.Retail.Application.Common.Security;
using System;
using System.Collections.Generic;

namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.UpdatePurchaseOrderDraft;

public sealed record UpdatePurchaseOrderLineInput(
    Guid ItemId,
    string Description,
    int ExpectedQuantity,
    decimal UnitCost);

public sealed record UpdatePurchaseOrderDraftCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid PurchaseOrderId,
    Guid? SupplierId,
    DateOnly? OrderDate,
    DateOnly? ExpectedDeliveryDate,
    string? SupplierReferenceNumber,
    string? Notes,
    IReadOnlyList<UpdatePurchaseOrderLineInput> Lines,
    SessionClaims? Session = null);

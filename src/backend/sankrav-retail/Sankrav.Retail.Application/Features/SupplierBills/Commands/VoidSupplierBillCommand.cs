using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.SupplierBills.Commands;

public sealed record VoidSupplierBillCommand(
    Guid Actor, Guid Shop, Guid Id, SupplierBillVoidRequest Request, SessionClaims? Session = null);

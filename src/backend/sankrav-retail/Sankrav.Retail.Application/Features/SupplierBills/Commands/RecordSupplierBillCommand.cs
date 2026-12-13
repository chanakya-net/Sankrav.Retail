using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.SupplierBills.Commands;

public sealed record RecordSupplierBillCommand(Guid Actor, Guid Shop, SupplierBillRequest Request, SessionClaims? Session = null);

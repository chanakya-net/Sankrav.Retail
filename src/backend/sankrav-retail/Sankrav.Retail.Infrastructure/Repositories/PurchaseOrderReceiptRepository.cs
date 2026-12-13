using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class PurchaseOrderReceiptRepository(ApplicationDbContext context)
    : RepositoryBase<PurchaseOrderReceipt>(context), IPurchaseOrderReceiptRepository;

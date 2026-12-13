using Sankrav.Retail.Application.Features.PurchaseOrders.Services;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Infrastructure.Services.PurchaseOrders;

internal sealed class PurchaseOrderNumberGenerator(
    IPurchaseOrderSequenceRepository sequenceRepository,
    IUnitOfWork unitOfWork) : IPurchaseOrderNumberGenerator
{
    public async Task<string> GenerateAsync(Guid shopId, int year, CancellationToken cancellationToken = default)
    {
        var sequence = await sequenceRepository.GetOrCreateByShopAndYearAsync(shopId, year, cancellationToken);

        var number = sequence.GetAndIncrement();
        sequenceRepository.Update(sequence);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return $"PO-{year}-{number:D6}";
    }
}

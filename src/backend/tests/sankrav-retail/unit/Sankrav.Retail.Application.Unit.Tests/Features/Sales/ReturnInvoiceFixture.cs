using NSubstitute;
using Sankrav.Retail.Application.Features.Payments.DTOs;
using Sankrav.Retail.Application.Features.Payments.Services;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales;

internal static class ReturnInvoiceFixture
{
    internal static void ArrangeOpenInvoice(this IInvoiceBalanceReader reader, Sale sale)
    {
        if (sale.CustomerId is not { } customerId)
        {
            return;
        }

        reader.GetForCustomerAsync(sale.ShopId, customerId, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns([new CustomerInvoiceBalanceDto(
                sale.Id, sale.InvoiceNumber, sale.SoldAt, sale.DueAmount, 0m, 0m, sale.DueAmount, null)]);
    }
}

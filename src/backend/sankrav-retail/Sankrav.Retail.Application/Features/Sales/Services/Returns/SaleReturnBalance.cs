using Sankrav.Retail.Application.Features.Payments.DTOs;
using Sankrav.Retail.Application.Features.Payments.Services;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Sales.Services.Returns;

public sealed class SaleReturnBalance(
    ICustomerLedgerEntryRepository ledger,
    IInvoiceBalanceReader invoices)
{
    internal async Task<decimal> GetCustomerDueAsync(Guid shopId, Guid customerId, CancellationToken ct) =>
        Math.Max(0m, await ledger.GetCustomerBalanceAsync(shopId, customerId, ct));

    internal async Task<ReturnDue> ReadAsync(
        Sale sale,
        IReadOnlyList<SaleReturn> activeReturns,
        decimal? requestedReduction,
        CancellationToken ct)
    {
        if (sale.CustomerId is not { } customerId)
        {
            return new(Math.Max(0m, sale.DueAmount - activeReturns.Sum(r => r.DueReductionAmount)), null, []);
        }

        var balance = await GetCustomerDueAsync(sale.ShopId, customerId, ct);
        if (balance == 0m || (requestedReduction is not > 0m && sale.DueAmount == 0m))
        {
            return new(0m, balance, []);
        }

        // Only an explicit override may draw on other invoices.
        var open = await invoices.GetForCustomerAsync(sale.ShopId, customerId, requestedReduction > 0m ? null : [sale.Id], ct);
        var sourceDue = open.FirstOrDefault(invoice => invoice.SaleId == sale.Id)?.OutstandingAmount ?? 0m;
        return new(Math.Min(balance, sourceDue), balance, open);
    }
}

internal sealed record ReturnDue(decimal SourceDue, decimal? CustomerDue, IReadOnlyList<CustomerInvoiceBalanceDto> Invoices)
{
    // Null preserves the original source-only representation. Freeze cross-invoice credits
    // at posting so later payments, reversals and voids cannot move them to another invoice.
    internal IReadOnlyDictionary<Guid, decimal>? Allocate(Guid sourceId, decimal reduction)
    {
        if (reduction <= SourceDue)
        {
            return null;
        }

        var allocations = new Dictionary<Guid, decimal>();
        var remaining = reduction;
        foreach (var invoice in Invoices.Where(i => i.OutstandingAmount > 0m)
            .OrderByDescending(i => i.SaleId == sourceId)
            .ThenBy(i => i.SoldAt)
            .ThenBy(i => i.InvoiceNumber, StringComparer.Ordinal)
            .ThenBy(i => i.SaleId))
        {
            var applied = Math.Min(remaining, invoice.OutstandingAmount);
            allocations.Add(invoice.SaleId, applied);
            remaining -= applied;
            if (remaining == 0m)
            {
                break;
            }
        }

        return allocations;
    }
}

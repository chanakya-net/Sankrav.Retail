using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.Suppliers.DTOs;

internal static class SupplierReadMapping
{
    internal static async Task<IReadOnlyList<SupplierDto>> EnrichAsync(
        ShopMembership viewer,
        IReadOnlyList<Supplier> suppliers,
        ISupplierLedgerEntryRepository ledger,
        CancellationToken ct)
    {
        if (!SeesBalances(viewer))
        {
            return suppliers.Select(s => ToDto(s, balanceDue: null)).ToList();
        }

        var balances = await ledger.GetSupplierBalancesAsync(viewer.ShopId, suppliers.Select(s => s.Id).ToArray(), ct);
        return suppliers.Select(s => ToDto(s, balances.GetValueOrDefault(s.Id))).ToList();
    }

    internal static bool SeesBalances(ShopMembership viewer) => viewer.Role is ShopRole.Owner or ShopRole.Manager;

    internal static SupplierDto ToDto(Supplier supplier, decimal? balanceDue = 0m) =>
        new(
            supplier.Id,
            supplier.IsSystem ? "Unassigned" : supplier.Name,
            supplier.ContactPersonName,
            supplier.ContactPersonPhone,
            supplier.Address,
            supplier.City,
            supplier.StateCode,
            supplier.Pin,
            supplier.IsSystem,
            supplier.IsActive,
            supplier.IsPreferred,
            balanceDue)
        {
            StateName = supplier.StateCode == SupplierGstProfile.OverseasStateCode
                ? "Other countries"
                : GstStateCodes.Find(supplier.StateCode)?.Name,
            RegistrationType = supplier.RegistrationType,
            Gstin = supplier.Gstin,
            Pan = supplier.Pan,
            LegalName = supplier.LegalName,
        };
}

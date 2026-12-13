using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Parties;
using Sankrav.Retail.Application.Features.Suppliers.DTOs;
using PartyGstLookupConstraints = Sankrav.Retail.Domain.Common.PartyGstLookupConstraints;
using SupplierConstraints = Sankrav.Retail.Domain.Common.SupplierConstraints;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.Suppliers.Commands.AddSupplier;

public sealed class AddSupplierCommandHandler(
    IUserRepository userRepository,
    ISupplierRepository supplierRepository,
    DefinitionCreationTransaction transaction,
    IUnitOfWork unitOfWork,
    PartyCreation creation,
    PartyCounterpartCreation counterpart)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<ErrorOr<SupplierDto>> HandleAsync(AddSupplierCommand command, CancellationToken cancellationToken)
    {
        var actor = await userRepository.GetByIdWithDetailsAsync(command.ActorUserId, cancellationToken);
        if (actor is null)
        {
            return Errors.Auth.UserNotFound;
        }

        var actorMembership = actor.ShopMemberships.FirstOrDefault(sm => sm.ShopId == command.ActiveShopId);
        if (actorMembership is null)
        {
            return Errors.Shop.MembershipNotFound;
        }

        if (actorMembership.Role != ShopRole.Owner)
        {
            return Errors.Supplier.UserIsNotOwner;
        }

        try
        {
            var result = await transaction.RunAsync<SupplierDto>(command.Session,
                (lease, ct) => CreateAsync(command, lease, ct), cancellationToken);
            if (!result.IsError)
            {
                creation.ClearDraft(command.GstLookupId);
            }

            return result;
        }
        catch (Exception ex) when (unitOfWork.IsUniqueViolation(ex, SupplierConstraints.GstinUnique))
        {
            return Errors.Supplier.GstinAlreadyUsed;
        }
        catch (Exception ex) when (unitOfWork.IsUniqueViolation(ex, PartyGstLookupConstraints.PrimaryKey))
        {
            return Errors.Shop.GstLookupExpired;
        }
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<SupplierDto>> CreateAsync(AddSupplierCommand command, ShopLicenceLease lease, CancellationToken ct)
    {
        if (lease.Decision.EnforcedDenial() is { } denial)
        {
            return denial;
        }

        var profile = SupplierGstProfile.Create(
            command.RegistrationType, command.Gstin, command.StateCode, command.Pan, command.LegalName);
        if (profile.IsError)
        {
            return profile.Errors;
        }

        if (await counterpart.SupplierGstinExistsAsync(command.ActiveShopId, profile.Value.Gstin, ct))
        {
            return Errors.Supplier.GstinAlreadyUsed;
        }

        var supplier = Supplier.Create(
            command.ActiveShopId,
            command.Name,
            command.ContactPersonName,
            command.ContactPersonPhone,
            new(command.Address, command.City, command.Pin),
            profile.Value,
            command.IsActive,
            command.IsPreferred);

        var lookup = creation.StageLookup(supplier, command.Session, command.GstLookupId);
        if (lookup.IsError)
        {
            return lookup.Errors;
        }

        if (command.AlsoAddAsCustomer)
        {
            var added = await counterpart.StageCustomerAsync(supplier, ct);
            if (added.IsError)
            {
                return added.Errors;
            }
        }

        await supplierRepository.AddAsync(supplier, ct);

        return SupplierReadMapping.ToDto(supplier);
    }
}

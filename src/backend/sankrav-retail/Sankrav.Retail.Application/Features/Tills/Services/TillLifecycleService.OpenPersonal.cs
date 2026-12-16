using ErrorOr;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Features.Tills.Commands.OpenPersonalTill;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using TillErrors = Sankrav.Retail.Application.Common.Errors.Errors.Till;

namespace Sankrav.Retail.Application.Features.Tills.Services;

public sealed partial class TillLifecycleService
{
#pragma warning disable CA1062 // An explicit null guard on command would change exception behavior.
    public async Task<ErrorOr<TillSessionDto>> OpenPersonalAsync(OpenPersonalTillCommand command, CancellationToken ct)
    {
        var validation = Validate(command, new OpenPersonalTillCommandValidator());
        if (validation.Count != 0)
        {
            return validation;
        }

        if (await shops.GetActiveRoleAsync(command.ActorUserId, command.ShopId, ct) is null)
        {
            return TillErrors.Forbidden;
        }

        var access = await ReceiptAccessAsync(
            command.ShopId,
            command.ActorUserId,
            FinancialOperationType.TillOpen,
            command.OperationKey,
            ct);
        if (access.IsError)
        {
            return access.Errors;
        }

        return await executor.ExecuteAsync<TillSessionDto>(
            new(
                command.ShopId,
                FinancialOperationType.TillOpen,
                command.OperationKey.Trim())
            { SuspensionAction = LicenceAction.OperationalCapacity },
            command.ActorUserId,
            command.ActorUserId,
            FinancialOperationHasher.Compute(
                new
                {
                    command.ActorUserId,
                    Name = command.Name.Trim(),
                    OpeningFloat = FinancialOperationHasher.NormalizeAmount(command.OpeningFloat)
                }),
            token => LockAndOpenPersonalTillAsync(command, token),
            ct);
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<TillSessionDto>> LockAndOpenPersonalTillAsync(
        OpenPersonalTillCommand command,
        CancellationToken token)
    {
        var gate = await LockShopForOpenAsync(command.ShopId, command.ActorUserId, token);
        if (gate.IsError)
        {
            return gate.Errors;
        }

        if (await tills.GetOpenSessionForCashierAsync(command.ShopId, command.ActorUserId, token) is not null)
        {
            return TillErrors.CashierAlreadyOpen;
        }

        var (licence, shop, today) = gate.Value;
        var personalTill = await LockOrCreatePersonalTillAsync(command, token);
        if (personalTill.IsError)
        {
            return personalTill.Errors;
        }

        var names = await users.GetDisplayNamesAsync(command.ShopId, [command.ActorUserId], token);
        if (!names.TryGetValue(command.ActorUserId, out var cashierName))
        {
            return TillErrors.Forbidden;
        }

        if (licence.CurrentDecision().EnforcedDenial() is { } currentDenial)
        {
            return currentDenial;
        }

        var opened = TillSession.Open(
            command.ShopId,
            personalTill.Value.Id,
            command.ActorUserId,
            command.Name.Trim(),
            cashierName,
            command.ActorUserId,
            clock.UtcNow,
            today,
            shop.BusinessTimeZoneId,
            command.OpeningFloat,
            overrideReason: null);
        if (opened.IsError)
        {
            return opened.Errors;
        }

        await tills.AddSessionAsync(opened.Value, token);
        await work.SaveChangesAsync(token);
        return await builder.BuildAsync(opened.Value, token);
    }

    private async Task<ErrorOr<(ShopLicenceLease Licence, Shop Shop, DateOnly Today)>> LockShopForOpenAsync(
        Guid shopId,
        Guid actorUserId,
        CancellationToken token)
    {
        var licence = await licenceFence.EnterAsync(shopId, LicenceAction.OperationalCapacity, token);
        if (licence.IsError)
        {
            return licence.Errors;
        }

        if (licence.Value.CurrentDecision().EnforcedDenial() is { } denied)
        {
            return denied;
        }

        if (!await policy.IsEnabledAsync(shopId, token))
        {
            return TillErrors.Disabled;
        }

        var shop = await shops.GetByIdAsync(shopId, token);
        if (shop is null)
        {
            return TillErrors.NotFound;
        }

        var today = clock.Today(shop.BusinessTimeZoneId);
        var fence = await periods.AuthorizeForWriteAsync(shopId, today, token);
        if (fence.IsError)
        {
            return fence.Errors;
        }

        var catalog = await tills.LockCatalogAsync(shopId, token);
        if (catalog != RowLockOutcome.Acquired)
        {
            return LockError(catalog);
        }

        if (!await policy.IsEnabledAsync(shopId, token))
        {
            return TillErrors.Disabled;
        }

        if (await shops.GetActiveRoleAsync(actorUserId, shopId, token) is null)
        {
            return TillErrors.Forbidden;
        }

        return (licence.Value, shop, today);
    }

    private async Task<ErrorOr<Till>> LockOrCreatePersonalTillAsync(
        OpenPersonalTillCommand command,
        CancellationToken token)
    {
        var existing = await tills.GetPersonalTillAsync(command.ShopId, command.ActorUserId, token);
        if (existing is null)
        {
            var created = Till.CreatePersonal(command.ShopId, command.ActorUserId, command.Name, clock.UtcNow);
            if (created.IsError)
            {
                return created.Errors;
            }

            await tills.AddTillAsync(created.Value, token);
            return created.Value;
        }

        var locked = await tills.LockTillAsync(command.ShopId, existing.Id, token);
        if (locked != RowLockOutcome.Acquired)
        {
            return LockError(locked);
        }

        var renamed = existing.Rename(command.Name);
        if (renamed.IsError)
        {
            return renamed.Errors;
        }

        return existing;
    }
}

using ErrorOr;
using FluentValidation;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.Tills.Commands.RecordTillCashMovement;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using TillErrors = Sankrav.Retail.Application.Common.Errors.Errors.Till;

namespace Sankrav.Retail.Application.Features.Tills.Services;

public sealed partial class TillLifecycleService(
    ITillRepository tills,
    IShopRepository shops,
    IUserRepository users,
    IOperationReceiptRepository receipts,
    ITillSessionPolicy policy,
    ITillPostingService posting,
    IFinancialOperationExecutor executor,
    IPostingPeriodPolicy periods,
    IUnitOfWork work,
    IBusinessClock clock,
    TillDtoBuilder builder,
    IShopLicenceFence licenceFence)
{
#pragma warning disable CA1062 // An explicit null guard on command would change exception behavior.
    public async Task<ErrorOr<TillSessionDto>> MoveAsync(RecordTillCashMovementCommand command, CancellationToken ct)
    {
        var validation = Validate(command, new RecordTillCashMovementCommandValidator());
        if (validation.Count != 0)
        {
            return validation;
        }

        var authorized = await AuthorizeSessionAsync(command.ShopId, command.ActorUserId, command.SessionId, null, ct);
        if (authorized.IsError)
        {
            return authorized.Errors;
        }

        var access = await ReceiptAccessAsync(
            command.ShopId,
            command.ActorUserId,
            FinancialOperationType.TillCashMovement,
            command.OperationKey,
            ct);
        if (access.IsError)
        {
            return access.Errors;
        }

        return await executor.ExecuteAsync<TillSessionDto>(
            new(
                command.ShopId,
                FinancialOperationType.TillCashMovement,
                command.OperationKey.Trim())
            { SuspensionAction = LicenceAction.OperationalCapacity },
                command.ActorUserId,
                command.SessionId,
                FinancialOperationHasher.Compute(
                    new
                    {
                        command.ActorUserId,
                        command.SessionId,
                        command.Direction,
                        Amount = FinancialOperationHasher.NormalizeAmount(command.Amount),
                        Reason = command.Reason.Trim(),
                        command.ExpectedVersion
                    }),
                token => LockAndMoveCashAsync(command, authorized, token), ct);
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<TillSession>> AuthorizeSessionAsync(
        Guid shopId,
        Guid actorId,
        Guid sessionId,
        string? reason,
        CancellationToken ct,
        bool terminal = false)
    {
        if (await shops.GetActiveRoleAsync(actorId, shopId, ct) is null)
        {
            return TillErrors.Forbidden;
        }

        var session = await tills.GetSessionAsync(shopId, sessionId, ct);
        if (session is null)
        {
            return TillErrors.SessionNotFound;
        }

        var auth = terminal
            ? await AuthorizeTerminalAsync(shopId, actorId, session.CashierId, reason, ct)
            : await policy.AuthorizeAsync(shopId, actorId, session.CashierId, ct);
        return auth.IsError ? auth.Errors : session;
    }

    private async Task<ErrorOr<TillSessionDto>> LockAndMoveCashAsync(
        RecordTillCashMovementCommand command,
        ErrorOr<TillSession> authorized,
        CancellationToken token)
    {
        var licence = await licenceFence.EnterAsync(command.ShopId, LicenceAction.OperationalCapacity, token);
        if (licence.IsError)
        {
            return licence.Errors;
        }

        if (licence.Value.CurrentDecision().EnforcedDenial() is { } denied)
        {
            return denied;
        }

        if (!await policy.IsEnabledAsync(command.ShopId, token))
        {
            return TillErrors.Disabled;
        }

        var original = authorized.Value;
        var fence = await periods.AuthorizeForWriteAsync(command.ShopId, original.BusinessDate, token);
        if (fence.IsError)
        {
            return fence.Errors;
        }

        var acquired = await posting.AcquireAsync(
            command.ShopId,
            command.ActorUserId,
            new(command.SessionId),
            original.BusinessDate,
            token);
        if (acquired.IsError)
        {
            return acquired.Errors;
        }

        var session = acquired.Value!;
        if (session.Version != command.ExpectedVersion)
        {
            return TillErrors.VersionConflict;
        }

        if (licence.Value.CurrentDecision().EnforcedDenial() is { } currentDenial)
        {
            return currentDenial;
        }

        var appended = await posting.AppendAsync(
            session,
            new(
                TillMovementSource.ManualCash,
                Guid.NewGuid(),
                command.Direction == 1m ? "cash-in" : "cash-out",
                [new(ReceiptTenderMethod.Cash, command.Amount, null, null, null, null)],
                command.Direction,
                clock.UtcNow,
                command.OperationKey.Trim(),
                command.Reason.Trim()),
            command.ActorUserId,
            token);
        if (appended.IsError)
        {
            return appended.Errors;
        }

        await work.SaveChangesAsync(token);
        return await builder.BuildAsync(session, token);
    }
    // Finalization preserves historical cashier facts even after that membership ends.
    // Trading and opening still require the active-cashier policy.
    private async Task<ErrorOr<Success>> AuthorizeTerminalAsync(
        Guid shopId,
        Guid actorId,
        Guid cashierId,
        string? reason,
        CancellationToken ct)
    {
        var role = await shops.GetActiveRoleAsync(actorId, shopId, ct);
        if (role is null)
        {
            return TillErrors.Forbidden;
        }

        if (actorId == cashierId)
        {
            return Result.Success;
        }

        if (!IsOwner(role))
        {
            return TillErrors.CashierMismatch;
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            return TillErrors.OverrideReasonRequired;
        }

        return Result.Success;
    }
    private async Task<ErrorOr<TillSession>> LockSessionAsync(Guid shopId, Guid sessionId, CancellationToken ct)
    {
        var locked = await tills.LockSessionAsync(shopId, sessionId, ct);
        if (locked != RowLockOutcome.Acquired)
        {
            return locked == RowLockOutcome.TimedOut ? TillErrors.Busy : TillErrors.SessionNotFound;
        }

        var session = await tills.ReloadSessionAsync(shopId, sessionId, ct);
        return session is null ? TillErrors.SessionNotFound : session;
    }
    private async Task<ErrorOr<Success>> ReceiptAccessAsync(
        Guid shopId,
        Guid actorId,
        FinancialOperationType type,
        string key,
        CancellationToken ct)
    {
        var receipt = await receipts.GetCompletedAsync(shopId, type, key.Trim(), ct);
        if (receipt is not null && receipt.ActorUserId != actorId && !IsOwner(await shops.GetActiveRoleAsync(actorId, shopId, ct)))
        {
            return TillErrors.Forbidden;
        }

        return Result.Success;
    }
    private static bool IsOwner(ShopRole? role) => role == ShopRole.Owner;
    private static Error LockError(RowLockOutcome outcome) => outcome == RowLockOutcome.TimedOut ? TillErrors.Busy : TillErrors.NotFound;
    private static List<Error> Validate<T>(T command, AbstractValidator<T> validator) =>
        validator.Validate(command).Errors.Select(x => Error.Validation(x.PropertyName, x.ErrorMessage)).ToList();
}

using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.PostingPeriods.DTOs;
using Sankrav.Retail.Application.Features.PostingPeriods.Services;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.PostingPeriods.Commands.ClosePostingPeriod;

/// <summary>
/// Closes a finished month. Owner only, with a reason and an operation key; the month's row is
/// locked <c>FOR UPDATE</c> so the close waits for every authorized posting to commit first.
/// </summary>
public sealed class ClosePostingPeriodCommandHandler(
    IShopRepository shopRepository,
    IPostingPeriodRepository periodRepository,
    IFinancialOperationExecutor operationExecutor,
    IUnitOfWork unitOfWork,
    IBusinessClock businessClock,
    ILiveSessionAuthority authority)
{
    private static readonly ClosePostingPeriodCommandValidator Validator = new();

#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.SourceCorrection)]
    public async Task<ErrorOr<PostingPeriodDto>> HandleAsync(
        ClosePostingPeriodCommand command,
        CancellationToken cancellationToken)
    {
        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return validation.Errors.Select(e => Error.Validation(e.ErrorCode, e.ErrorMessage)).ToList();
        }

        var runner = new PostingPeriodTransitionRunner(
            shopRepository,
            periodRepository,
            operationExecutor,
            unitOfWork,
            businessClock,
            authority);
        return await runner.RunAsync(
            new(
                FinancialOperationType.PostingPeriodClose,
                command.ShopId,
                command.ActorUserId,
                command.PeriodStart,
                command.Reason,
                command.OperationKey),
            command.Session,
            (period, now, today, _) => Task.FromResult(period.Close(command.ActorUserId, now, today, command.Reason)),
            cancellationToken);
    }
#pragma warning restore CA1062
}

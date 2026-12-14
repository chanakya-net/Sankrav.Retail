using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Auth.Commands.RequestAccountDeletion;

public sealed class RequestAccountDeletionCommandHandler(
    IMembershipAuthorityRepository accounts,
    ILiveSessionAuthority sessions,
    TimeProvider clock)
{
    [LicenceAction(LicenceAction.Authentication)]
    public async Task<ErrorOr<bool>> HandleAsync(RequestAccountDeletionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!command.Confirmed)
        {
            return Errors.Auth.DeletionConfirmationRequired;
        }

        // Serialize duplicate requests on the identity, even when it has no shop.
        var session = command.Session;
        await using var transaction = await accounts.BeginAsync(cancellationToken);
        var locked = await accounts.TryLockUserAsync(session.UserId, forShare: false, cancellationToken);
        if (locked == RowLockOutcome.TimedOut)
        {
            return Errors.Auth.DeletionRequestBusy;
        }

        if (locked != RowLockOutcome.Acquired || !await sessions.IsValidAsync(session, cancellationToken))
        {
            return Errors.Auth.SessionInvalidated;
        }

        var user = await accounts.FindUserAsync(session.UserId, cancellationToken);
        if (user is null)
        {
            return Errors.Auth.SessionInvalidated;
        }

        user.RequestAccountDeletion(clock.GetUtcNow());
        return await accounts.CommitAsync(cancellationToken) ? true : Errors.Auth.DeletionRequestBusy;
    }
}

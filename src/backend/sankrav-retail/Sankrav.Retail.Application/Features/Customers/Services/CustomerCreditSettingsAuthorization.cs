using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Customers.Services;

/// <summary>
/// Credit settings (limit, policy, terms) are an owner's or manager's decision: a staff member who
/// could raise a limit could also step around the override rule.
/// </summary>
internal static class CustomerCreditSettingsAuthorization
{
    /// <summary>Whether the actor may set credit settings. A null actor is a trusted internal caller.</summary>
    public static async Task<ErrorOr<bool>> CanChangeAsync(
        IUserRepository userRepository,
        Guid? actorUserId,
        Guid shopId,
        CancellationToken cancellationToken)
    {
        if (actorUserId is not { } userId)
        {
            return true;
        }

        var membership = await userRepository.FindShopMembershipAsync(userId, shopId, cancellationToken);
        if (membership.IsError)
        {
            return membership.FirstError;
        }

        return membership.Value.Role is ShopRole.Owner or ShopRole.Manager;
    }
}

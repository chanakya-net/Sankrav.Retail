using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Sankrav.Retail.Infrastructure.Services.Auth;

internal sealed class InvitationOnboardingPolicy(IOptions<InvitationOnboardingOptions> options)
    : IInvitationOnboardingPolicy
{
    public bool ProvisionPendingUsersEnabled => options.Value.Enabled;
}

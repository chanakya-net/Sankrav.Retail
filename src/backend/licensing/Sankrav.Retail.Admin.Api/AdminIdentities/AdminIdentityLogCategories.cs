namespace Sankrav.Retail.Admin.Api.AdminIdentities;

/// <summary>
/// The log categories the invitation and recovery events have always been written under. They name the classes that
/// wrote the events before the routes dispatched through Wolverine, so a level override or a log query keyed on a
/// category keeps matching.
/// </summary>
internal static class AdminIdentityLogCategories
{
    internal const string GatewayWebhook = "Sankrav.Retail.Admin.Application.Payments.ReceiveGatewayWebhookHandler";
    internal const string Invite = "Sankrav.Retail.Admin.Application.AdminIdentities.InviteAdminHandler";
    internal const string Acceptance = "Sankrav.Retail.Admin.Application.AdminIdentities.AcceptAdminInvitationHandler";
    internal const string Recovery = "Sankrav.Retail.Admin.Application.AdminIdentities.AdminRecoveryHandler";
}

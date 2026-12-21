using System.Text.RegularExpressions;
using System.Reflection;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace Sankrav.Retail.Admin.Integration.Tests;

/// <summary>
/// Licensing discovers its handlers by convention in Licensing.Application, as merchant does. The discovered set must be
/// exactly the handlers controllers dispatch to: an inner workflow named <c>*Handler</c> would become a handler too.
/// </summary>
public sealed partial class WolverineHandlerGraphTests
{
    /// <summary>Every handler licensing controllers dispatch to, by full name.</summary>
    private static readonly string[] Expected =
    [
        "Sankrav.Retail.Admin.Application.AdminIdentities.AcceptAdminInvitationCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.AuthorizeInvitationManagementQueryHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.CompleteMfaEnrollmentCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.ContinueRecoveryEnrollmentCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.InviteAdminCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.ListAdminCapabilitiesQueryHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.ListAdminDeviceSessionsQueryHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.RedeemRecoveryCodeCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.RedeemRecoveryResetCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.RefreshAdminSessionCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.ReviewRecoveryResetCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.RevokeAdminDeviceSessionCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.SignInAdminCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.SignOutAdminCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.StartMfaEnrollmentCommandHandler",
        "Sankrav.Retail.Admin.Application.AdminIdentities.UpdateAdminCapabilitiesCommandHandler",
        "Sankrav.Retail.Admin.Application.Audit.ReadAdminAuditQueryHandler",
        "Sankrav.Retail.Admin.Application.Billing.ReadBillingAccountAccessQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.AcceptBillingInvitationCommandHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.AcceptBillingOwnershipTransferCommandHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.CreateBillingAccountCommandHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.EditBillingMemberNameCommandHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.IssueBillingInvitationCommandHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.IssueBillingInvitationProofCommandHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.IssueBillingOwnershipTransferCommandHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.ListBillingAccountsQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.LookupBillingMemberQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.PreviewBillingOwnershipTransferQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.ReadBillingInvitationInboxQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.ReadBillingOwnerRevisionQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.ReadBillingOwnershipInboxQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.ReadBillingOwnershipQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.ReadBillingRosterQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.RecoverBillingOwnershipAcceptanceQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.RecoverBillingOwnershipIssueQueryHandler",
        "Sankrav.Retail.Admin.Application.BillingAccounts.RemoveBillingManagerCommandHandler",
        "Sankrav.Retail.Admin.Application.Bootstrap.ConsumeBootstrapProofCommandHandler",
        "Sankrav.Retail.Admin.Application.Bootstrap.ReadBootstrapContextQueryHandler",
        "Sankrav.Retail.Admin.Application.Bootstrap.ResumeBootstrapEnrollmentCommandHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.ListPlanDraftsQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.PreviewPlanPublicationCommandHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.PreviewTrialPolicyPublicationCommandHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.PublishPlanVersionCommandHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.PublishTrialPolicyVersionCommandHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.ReadBillingChangeStampsQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.ReadCatalogueHistoryQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.ReadPublishedCatalogueQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.ReadPublishedPlanVersionQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.ReadTrialPolicyDraftQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.RecoverCataloguePublicationQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.RecoverPlanRetirementQueryHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.RetirePlanVersionCommandHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.SavePlanDraftCommandHandler",
        "Sankrav.Retail.Admin.Application.Catalogue.SaveTrialPolicyDraftCommandHandler",
        "Sankrav.Retail.Admin.Application.Changes.CreateCapacityReductionOrderCommandHandler",
        "Sankrav.Retail.Admin.Application.Changes.PreviewCapacityReductionCommandHandler",
        "Sankrav.Retail.Admin.Application.Changes.ReadCapacityReductionPreviewShopsQueryHandler",
        "Sankrav.Retail.Admin.Application.Changes.ReadCapacityReductionQueryHandler",
        "Sankrav.Retail.Admin.Application.Changes.ReadCapacityReductionShopsQueryHandler",
        "Sankrav.Retail.Admin.Application.Changes.RecoverCapacityReductionQueryHandler",
        "Sankrav.Retail.Admin.Application.Changes.ResolveCapacityReductionCommandHandler",
        "Sankrav.Retail.Admin.Application.Changes.ScheduleCapacityReductionCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ApplyShopAffiliationDecisionCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ApproveCoverageExceptionCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ApproveCoverageTransferCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.AssignCoverageSlotCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.DecideCoverageTransferConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ListCoverageExceptionsQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ListCoverageTransfersQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ListCustomerCoverageTransfersQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ListShopAffiliationsQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.PreviewCoverageExceptionCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.PreviewCoverageTransferCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.PreviewCustomerCoverageTransferQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageReplacementExceptionForOwnerQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageReplacementExceptionsQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageReplacementForOwnerQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageReplacementsQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageSlotForOwnerQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageSlotsQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageTransferForOwnerQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadCoverageTransferQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadDevicePermitsQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ReadShopAffiliationForOwnerQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RecoverCoverageExceptionApprovalQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RecoverCoverageReplacementExceptionQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RecoverCoverageReplacementQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RecoverCoverageSlotAssignmentQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RecoverCoverageTransferApprovalQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RecoverCoverageTransferConsentQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RecoverCoverageTransferRequestQueryHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RequestCoverageReplacementExceptionCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RequestCoverageTransferCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.RequestShopAffiliationCommandHandler",
        "Sankrav.Retail.Admin.Application.Coverage.ScheduleCoverageReplacementCommandHandler",
        "Sankrav.Retail.Admin.Application.Documents.ListCustomerBillingDocumentsQueryHandler",
        "Sankrav.Retail.Admin.Application.Documents.PreviewBillingDocumentSupersessionCommandHandler",
        "Sankrav.Retail.Admin.Application.Documents.PreviewBillingDocumentUploadCommandHandler",
        "Sankrav.Retail.Admin.Application.Documents.ReadBillingDocumentsQueryHandler",
        "Sankrav.Retail.Admin.Application.Documents.ReadCustomerBillingDocumentContentQueryHandler",
        "Sankrav.Retail.Admin.Application.Documents.RecoverBillingDocumentUploadQueryHandler",
        "Sankrav.Retail.Admin.Application.Documents.SupersedeBillingDocumentCommandHandler",
        "Sankrav.Retail.Admin.Application.Documents.UploadBillingDocumentCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.AcknowledgeEntitlementSnapshotCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.ReconcileEntitlementSnapshotCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordCapacityReceiptCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordCoverageExceptionConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordCoverageExceptionReceiptCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordCoverageSlotConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordCoverageTransferConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordCoverageTransferReceiptCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordDeviceObservationCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordReductionReceiptCommandHandler",
        "Sankrav.Retail.Admin.Application.Entitlements.RecordReplacementConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Grants.GrantComplimentaryAccessCommandHandler",
        "Sankrav.Retail.Admin.Application.Grants.PreviewComplimentaryGrantCommandHandler",
        "Sankrav.Retail.Admin.Application.Grants.RecoverComplimentaryGrantQueryHandler",
        "Sankrav.Retail.Admin.Application.Notifications.ApproveBillingContactCommandHandler",
        "Sankrav.Retail.Admin.Application.Notifications.ConfirmBillingContactProofCommandHandler",
        "Sankrav.Retail.Admin.Application.Notifications.ConfirmBillingContactSelfConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Notifications.ListBillingContactsQueryHandler",
        "Sankrav.Retail.Admin.Application.Notifications.ReadAccountLicenseNoticesQueryHandler",
        "Sankrav.Retail.Admin.Application.Notifications.ReadProviderLicenseNoticesQueryHandler",
        "Sankrav.Retail.Admin.Application.Notifications.ReadShopLicenseNoticesQueryHandler",
        "Sankrav.Retail.Admin.Application.Notifications.RevokeBillingContactByHolderCommandHandler",
        "Sankrav.Retail.Admin.Application.Notifications.RevokeBillingContactByOwnerCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.AcceptCheckoutOrderCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.ConfirmManualPaymentCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.CreateCheckoutOrderCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.DecidePaymentReviewCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.ListCheckoutPaymentConfirmationsQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ListPaymentConfirmationsQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ListPaymentReviewsQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.PreviewManualPaymentCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadCheckoutOrderQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadCheckoutPaymentConfirmationDocumentQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadCheckoutPaymentQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadCheckoutShopsQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadManualPaymentEvidenceQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadManualPaymentQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadPaymentConfirmationDocumentQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadPaymentProviderStatusQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadPaymentReviewQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReadPaymentRoutingQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.ReceiveGatewayWebhookCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.RecoverManualPaymentQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.RecoverPaymentProviderSelectionQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.RecoverPaymentReviewDecisionQueryHandler",
        "Sankrav.Retail.Admin.Application.Payments.SelectPaymentProviderCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.SimulateCheckoutCaptureCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.StartCheckoutPaymentCommandHandler",
        "Sankrav.Retail.Admin.Application.Payments.VerifyCheckoutPaymentCommandHandler",
        "Sankrav.Retail.Admin.Application.Refunds.ApproveRefundCommandHandler",
        "Sankrav.Retail.Admin.Application.Refunds.CreateRefundRequestCommandHandler",
        "Sankrav.Retail.Admin.Application.Refunds.ListRefundIntakeQueryHandler",
        "Sankrav.Retail.Admin.Application.Refunds.ListRefundRequestsQueryHandler",
        "Sankrav.Retail.Admin.Application.Refunds.PreviewRefundApprovalCommandHandler",
        "Sankrav.Retail.Admin.Application.Refunds.RecheckRefundRequestCommandHandler",
        "Sankrav.Retail.Admin.Application.Refunds.RecoverRefundApprovalQueryHandler",
        "Sankrav.Retail.Admin.Application.Registrations.ReadRegisteredShopsQueryHandler",
        "Sankrav.Retail.Admin.Application.Registrations.ReceiveShopRegistrationCommandHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadAccessAttentionQueryHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadAccessOverviewQueryHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadAccountTimelineQueryHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadBillingDescriptorsQueryHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadFinanceAttentionQueryHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadMerchantOrderLookupQueryHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadMoneyReportQueryHandler",
        "Sankrav.Retail.Admin.Application.Reporting.ReadProviderBillingLookupQueryHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.CloseShopCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ConfirmAccountClosureCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ConfirmReopeningCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ConfirmSuspensionCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ConfirmSuspensionReleaseCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ListShopReopeningChoicesQueryHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ListSuspensionsQueryHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.PreviewReopeningCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.PreviewSuspensionCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.PreviewSuspensionReleaseCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ProposeAccountClosureCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ReadAccountClosureQueryHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ReadOwnerClosureProposalQueryHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.ReadSuspensionQueryHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.RecordOwnerClosureNoticeCommandHandler",
        "Sankrav.Retail.Admin.Application.Restrictions.RecordReopeningConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Status.ReadAccountClosuresQueryHandler",
        "Sankrav.Retail.Admin.Application.Status.ReadAccountStatusQueryHandler",
        "Sankrav.Retail.Admin.Application.Status.ReadCustomerAccountStatusQueryHandler",
        "Sankrav.Retail.Admin.Application.Status.ReadCustomerShopStatusQueryHandler",
        "Sankrav.Retail.Admin.Application.Status.ReadShopStatusQueryHandler",
        "Sankrav.Retail.Admin.Application.Status.ReadSubscriptionCancellationQueryHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.ConvertCapacityQuoteCommandHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.CreateCapacityChangeQuoteCommandHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.ReadCapacityChangeShopsQueryHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.ReadCustomerSubscriptionCancellationQueryHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.RecoverSubscriptionCancellationQueryHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.RecoverSubscriptionCancellationWithdrawalQueryHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.ScheduleSubscriptionCancellationCommandHandler",
        "Sankrav.Retail.Admin.Application.Subscriptions.WithdrawSubscriptionCancellationCommandHandler",
        "Sankrav.Retail.Admin.Application.Trials.ApplyShopTrialConsentCommandHandler",
        "Sankrav.Retail.Admin.Application.Trials.ExtendTrialCommandHandler",
        "Sankrav.Retail.Admin.Application.Trials.PreviewShopTrialQueryHandler",
        "Sankrav.Retail.Admin.Application.Trials.PreviewTrialExtensionCommandHandler",
        "Sankrav.Retail.Admin.Application.Trials.RecoverTrialExtensionQueryHandler",
    ];

    [Fact]
    public async Task The_registered_handlers_are_exactly_the_listed_ones()
    {
        await using var api = DispatchHosts.Licensing();

        var handlers = DispatchHosts.Chains(api.Services)
            .SelectMany(chain => chain.Handlers)
            .Select(handler => handler.HandlerType.FullName!)
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(Expected, handlers);
    }

    /// <summary>
    /// A message dispatches to exactly one handler: one chain per message type, one handler call per chain. A second
    /// <c>Handle</c> for the same message (in another class, or an overload) would run both or fail at dispatch.
    /// </summary>
    [Fact]
    public async Task Every_message_type_has_one_chain_with_one_handler()
    {
        await using var api = DispatchHosts.Licensing();

        var chains = DispatchHosts.Chains(api.Services);

        Assert.Equal(Expected.Length, chains.Length);
        Assert.Empty(chains
            .GroupBy(chain => chain.MessageType)
            .Where(type => type.Count() > 1)
            .Select(type => type.Key.Name));
        Assert.Empty(chains.Where(chain => chain.Handlers.Count != 1).Select(chain => chain.MessageType.Name));
    }

    /// <summary>
    /// The messages the licensing controllers construct are exactly the handled ones: none is dispatched without a
    /// handler chain, and no handler waits for a message nothing sends. Only controllers dispatch, so their sources are
    /// the dispatch sites.
    /// </summary>
    [Fact]
    public async Task Controllers_dispatch_exactly_the_handled_messages()
    {
        await using var api = DispatchHosts.Licensing();
        var handled = DispatchHosts.Chains(api.Services)
            .Select(chain => chain.MessageType.Name)
            .ToHashSet(StringComparer.Ordinal);

        var sources = Path.Combine(ProjectPaths.Root, "src/backend/licensing/Sankrav.Retail.Admin.Api");
        var constructed = Directory.EnumerateFiles(sources, "*Controller.cs", SearchOption.AllDirectories)
            .SelectMany(file => ConstructedMessage().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups["type"].Value)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(handled.Order(StringComparer.Ordinal), constructed.Order(StringComparer.Ordinal));
    }

    [GeneratedRegex(@"\bnew\s+(?<type>\w+(?:Command|Query))\s*\(")]
    private static partial Regex ConstructedMessage();

    /// <summary>
    /// Wolverine builds a handler from its constructor and ignores service keys: it resolved an unkeyed
    /// <see cref="TimeProvider"/> to a keyed billing clock. A handler takes such a service through a registered wrapper.
    /// </summary>
    [Fact]
    public async Task No_handler_takes_a_service_that_has_keyed_registrations()
    {
        HashSet<Type> keyed = [];
        await using var api = DispatchHosts.Licensing(services => keyed = services
            .Where(service => service.IsKeyedService)
            .Select(service => service.ServiceType)
            .ToHashSet());

        var parameters = DispatchHosts.Chains(api.Services)
            .SelectMany(chain => chain.Handlers)
            .SelectMany(handler => handler.HandlerType.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Concat(handler.Method.GetParameters()));

        Assert.Empty(parameters
            .Where(parameter => keyed.Contains(parameter.ParameterType))
            .Select(parameter => $"{parameter.Member.DeclaringType!.Name}({parameter.Name})"));
    }

    /// <summary>
    /// Wolverine decides per dependency whether to ask the container or to build it itself from its constructor (keys
    /// ignored, a test's lambda override bypassed, a scoped service made twice in one message). The generated code must
    /// construct only the handler and locate every dependency from the message's scope. Compiled at run time here on
    /// every path, from production's registrations, so the source is what <c>codegen write</c> writes.
    /// </summary>
    [Fact]
    public async Task Generated_handlers_locate_every_dependency_from_the_message_scope()
    {
        await using var api = DispatchHosts.Licensing(services => services.CritterStackDefaults(options =>
        {
            options.Production.GeneratedCodeMode = TypeLoadMode.Dynamic;
            options.Production.AssertAllPreGeneratedTypesExist = false;
        }));
        var graph = DispatchHosts.Graph(api.Services);

        Assert.NotEmpty(graph.Chains);
        Assert.All(graph.Chains, chain =>
        {
            var handler = graph.HandlerFor(chain.MessageType)!.GetType();
            var code = SourceCode(chain);
            Assert.Contains($"class {handler.Name}", code, StringComparison.Ordinal);
            var handlerTypes = chain.Handlers.Select(call => call.HandlerType.FullName!).ToHashSet();
            Assert.All(Constructed().Matches(code), match => Assert.Contains(match.Groups["type"].Value, handlerTypes));
            Assert.All(Located().Matches(code), match => Assert.Equal("serviceScope.ServiceProvider", match.Groups["from"].Value));
            Assert.NotEmpty(Located().Matches(code));
        });
    }

    /// <summary>
    /// The handler classes the host loaded (pre-generated on the script and CI path) hold no dependency Wolverine
    /// resolved once for them, as it does for a singleton: their only constructor parameter is the scope factory.
    /// </summary>
    [Fact]
    public async Task Loaded_handler_classes_take_only_the_scope_factory()
    {
        await using var api = DispatchHosts.Licensing();
        var graph = DispatchHosts.Graph(api.Services);

        Assert.NotEmpty(graph.Chains);
        Assert.All(graph.Chains, chain => Assert.Equal(
            [typeof(IServiceScopeFactory)],
            graph.HandlerFor(chain.MessageType)!.GetType().GetConstructors().Single().GetParameters()
                .Select(parameter => parameter.ParameterType)));
    }

    /// <summary>Wolverine keeps the source of a chain it compiled at run time on an internal property.</summary>
    private static string SourceCode(HandlerChain chain) =>
        (string?)typeof(HandlerChain).GetProperty("SourceCode", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(chain)
        ?? throw new InvalidOperationException($"No source was kept for {chain.MessageType.Name}.");

    [GeneratedRegex(@"\bnew\s+(?<type>[A-Za-z_][\w.]*)\s*\(")]
    private static partial Regex Constructed();

    [GeneratedRegex(@"GetRequiredService<[^>]+>\((?<from>[^)]*)\)")]
    private static partial Regex Located();

    [Fact]
    public async Task Dispatch_writes_no_failure_log_and_no_exception_event_of_its_own()
    {
        await using var api = DispatchHosts.Licensing();

        var options = api.Services.GetRequiredService<IWolverineRuntime>().Options;

        Assert.False(options.Tracking.RecordExceptionsOnSpans);
        Assert.All(DispatchHosts.Chains(api.Services), chain => Assert.Equal(LogLevel.None, chain.FailureLogLevel));
    }
}

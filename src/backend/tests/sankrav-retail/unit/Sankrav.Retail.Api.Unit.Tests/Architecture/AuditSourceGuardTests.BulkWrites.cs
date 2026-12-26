using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Sankrav.Retail.Api.Unit.Tests.Architecture;

public sealed partial class AuditSourceGuardTests
{
    private static readonly HashSet<string> BulkMutationMethods =
    [
        with(StringComparer.Ordinal),
        "ExecuteUpdate",
        "ExecuteUpdateAsync",
        "ExecuteDelete",
        "ExecuteDeleteAsync",
    ];

    private static readonly HashSet<string> RawSqlMethods =
    [
        with(StringComparer.Ordinal),
        "ExecuteSql",
        "ExecuteSqlAsync",
        "ExecuteSqlRaw",
        "ExecuteSqlRawAsync",
        "ExecuteSqlInterpolated",
        "ExecuteSqlInterpolatedAsync",
        "FromSql",
        "FromSqlRaw",
        "FromSqlInterpolated",
    ];

    private static readonly Dictionary<string, string> BulkWriteAllowlist = new(StringComparer.Ordinal)
    {
        // Audit outbox infrastructure
        ["Sankrav.Retail.Infrastructure/Repositories/AuditOutboxRepository.cs::DeleteShippedAsync"] =
            "NotAudited: Shipper drains already-archived audit_outbox rows.",
        ["Sankrav.Retail.Infrastructure/Repositories/IdentityAuditOutboxRepository.cs::DeleteShippedAsync"] =
            "NotAudited: Identity shipper drains already-archived identity_audit_outbox rows.",
        ["Sankrav.Retail.Infrastructure/Services/Audit/AuditOutboxWriter.cs::WriteAsync"] =
            "Audited: Single-statement autocommit INSERT for AuditedReadFilter downloads and reports (design §3.2 exception).",
        ["Sankrav.Retail.Infrastructure/Services/Audit/IdentityAuditOutboxWriter.cs::WriteAsync"] =
            "Audited: Single-statement autocommit INSERT for account-scoped billing downloads in identity_audit_outbox.",

        // Central account state, delivery and admission
        ["Sankrav.Retail.Infrastructure/Account/AccountEffects.cs::ApplyAsync"] =
            "NotAudited: Reserve review cases without duplicates and advance profile versions monotonically.",
        ["Sankrav.Retail.Infrastructure/Account/AccountEffects.cs::ContactAsync"] =
            "NotAudited: Couple a newer contact version to invalidation of the verified email in one writable CTE.",
        ["Sankrav.Retail.Infrastructure/Account/AccountEffects.cs::RevisionAsync"] =
            "NotAudited: Raise the revision floor and apply account restrictions atomically across event replays.",
        ["Sankrav.Retail.Infrastructure/Account/AccountInbox.cs::LogoutAsync"] =
            "NotAudited: Deduplicate logout notices by issuer and ID and resolve their original session binding.",
        ["Sankrav.Retail.Infrastructure/Account/AccountInbox.cs::MarkAsync"] =
            "NotAudited: Mark one event applied under the stream lock in the effects transaction.",
        ["Sankrav.Retail.Infrastructure/Account/AccountInbox.cs::QuarantineAsync"] =
            "NotAudited: Upsert quarantine even if a conflicting first delivery rolled back stream creation.",
        ["Sankrav.Retail.Infrastructure/Account/AccountInbox.cs::RevokeQuarantineAsync"] =
            "NotAudited: Page affected links from the persisted sweep cursor and advance it in the same transaction.",
        ["Sankrav.Retail.Infrastructure/Account/AccountMaintenance.cs::CleanupAsync"] =
            "NotAudited: Bound each PostgreSQL retention delete by ctid and read backlog counts in one statement.",
        ["Sankrav.Retail.Infrastructure/Account/AccountMaintenance.cs::PurgeEndedSessionsAsync"] =
            "NotAudited: Scheduled retention delete of long-expired sessions and their refresh tokens.",
        ["Sankrav.Retail.Infrastructure/Account/AccountMaintenance.cs::RunAsync"] =
            "NotAudited: Acquire the worker lease by conditional upsert using the database clock across replicas.",
        ["Sankrav.Retail.Infrastructure/Account/AccountMaintenance.cs::SendAsync"] =
            "NotAudited: Apply retry scheduling and acknowledgement to the same termination in a conditional update.",
        ["Sankrav.Retail.Infrastructure/Account/AccountState.cs::LockAsync"] =
            "NotAudited: Initialize the issuer cursor idempotently and serialize first admission with a transaction advisory lock.",
        ["Sankrav.Retail.Infrastructure/Account/AccountState.cs::RememberAsync"] =
            "NotAudited: Preserve revocation across replay through an idempotent tombstone upsert.",
        ["Sankrav.Retail.Infrastructure/Account/AccountState.cs::RevokeAsync"] =
            "NotAudited: Invalidate matching live sessions in one statement under the account transaction.",
        ["Sankrav.Retail.Infrastructure/Account/AccountState.cs::SignOutAsync"] =
            "NotAudited: Enqueue each central session exactly once using its unique termination key.",
        ["Sankrav.Retail.Infrastructure/Account/AdmissionStore.cs::BindAsync"] =
            "NotAudited: Reserve the central session binding only if it does not conflict with an existing subject.",
        ["Sankrav.Retail.Infrastructure/Account/AdmissionStore.cs::RecordCollisionAsync"] =
            "NotAudited: Coalesce repeated email conflicts into one operator review record per subject.",
        ["Sankrav.Retail.Infrastructure/Account/AdmissionStore.cs::RecordJoinAsync"] =
            "Audited: Keep the accepted invitation audit unique across retried handoffs.",
        ["Sankrav.Retail.Infrastructure/Account/AppAttempts.cs::StartAsync"] =
            "NotAudited: Store only the hashed handle with installation proof and a bounded deadline.",
        ["Sankrav.Retail.Infrastructure/Account/BrowserAttempts.cs::CancelAsync"] =
            "NotAudited: Discard the short-lived browser attempt directly by hashed handle.",
        ["Sankrav.Retail.Infrastructure/Account/BrowserAttempts.cs::CreateAsync"] =
            "NotAudited: Insert a new protected correlation record with its original deadline and hashed handle.",
        ["Sankrav.Retail.Infrastructure/Account/BrowserAttempts.cs::StageAsync"] =
            "NotAudited: Require the claimed phase and preserve the app binding when replacing protected evidence.",
        ["Sankrav.Retail.Infrastructure/Account/DeletionReviews.cs::RespondAsync"] =
            "NotAudited: Persist review revisions and schedule retries only for the current unsent revision.",
        ["Sankrav.Retail.Infrastructure/Account/DeletionReviews.cs::SendAsync"] =
            "NotAudited: Acknowledge only the matching review revision so a late receipt cannot mark a newer revision sent.",
        ["Sankrav.Retail.Infrastructure/Account/DeletionReviews.cs::RunAsync"] =
            "NotAudited: Page due reviews joined to account links and defer the next ownership check.",
        ["Sankrav.Retail.Infrastructure/Account/InvitationDelivery.cs::ClaimAsync"] =
            "NotAudited: Reserve a due invitation for delivery using a conditional update under the tenant scope.",
        ["Sankrav.Retail.Infrastructure/Account/InvitationDelivery.cs::FinishAsync"] =
            "NotAudited: Reject stale delivery replies when the offer has been withdrawn or superseded.",
        ["Sankrav.Retail.Infrastructure/Account/ProtectionGate.cs::MarkAsync"] =
            "NotAudited: Record protection only if its durable signal is acknowledged and the stream remains current.",
        ["Sankrav.Retail.Infrastructure/Account/ProtectionGate.cs::QueueAsync"] =
            "NotAudited: Reserve one stable signal per link and kind despite concurrent protection attempts.",
        ["Sankrav.Retail.Infrastructure/Account/ProtectionGate.cs::SendAsync"] =
            "NotAudited: Couple signal acknowledgement to its link update and preserve later retry deadlines.",
        ["Sankrav.Retail.Infrastructure/Account/SessionEvidence.cs::CheckAsync"] =
            "NotAudited: Advance verified time monotonically without reviving revoked or expired provider sessions.",

        // Identity, sessions, tokens, realtime leases
        ["Sankrav.Retail.Infrastructure/Repositories/AuthSessionRepository.cs::RevokeAllAsync"] =
            "Audited at caller: AuthSessionService stages identity audit events.",
        ["Sankrav.Retail.Infrastructure/Repositories/RowLocks.cs::RevokeAsync"] =
            "NotAudited: Credential refresh token revocation.",
        ["Sankrav.Retail.Infrastructure/Services/Realtime/PostgresRealtimeConnectionRegistry.cs::RemoveAsync"] =
            "NotAudited: Ephemeral SignalR connection lease removal.",
        ["Sankrav.Retail.Infrastructure/Services/Realtime/PostgresRealtimeConnectionRegistry.cs::RemoveExpiredAsync"] =
            "NotAudited: Ephemeral SignalR connection lease cleanup.",

        // Background export retention & worker lease heartbeats
        ["Sankrav.Retail.Infrastructure/Services/Exports/ExportJobLeaseKeeper.cs::TryRenewAsync"] =
            "NotAudited: Worker lease heartbeat on export_jobs.",
        ["Sankrav.Retail.Infrastructure/Services/Exports/ExportJobRetentionWorker.cs::MarkJobsExpiredAsync"] =
            "NotAudited: Scheduled retention expiry of old export_jobs.",
        ["Sankrav.Retail.Infrastructure/Services/Exports/TallyExportTracking.cs::ClearExpiredFilesAsync"] =
            "NotAudited: Scheduled retention cleanup of expired tally_export_batches storage keys.",
        ["Sankrav.Retail.Infrastructure/Services/Expiry/OfflineExpiryEvidenceRetentionWorker.cs::DeleteUnneededBatchAsync"] =
            "NotAudited: Scheduled retention delete of expired offline_expiry_evidence no unfinished invoice needs.",

        // Sequence initializers, idempotency receipts, and no-op row locks
        ["Sankrav.Retail.Infrastructure/Repositories/GstReturnPeriodRepository.cs::InsertIfMissingAsync"] =
            "NotAudited: ON CONFLICT DO NOTHING initializer for gst_return_periods.",
        ["Sankrav.Retail.Infrastructure/Repositories/PostingPeriodRepository.cs::InsertIfMissingAsync"] =
            "NotAudited: ON CONFLICT DO NOTHING initializer for posting_periods.",
        ["Sankrav.Retail.Infrastructure/Repositories/ItemBarcodeSequenceRepository.cs::GetNextCodeAsync"] =
            "NotAudited: ON CONFLICT DO NOTHING initializer for item_barcode_sequences.",
        ["Sankrav.Retail.Infrastructure/Repositories/ServiceRepository.cs::AllocateCodeAsync"] =
            "NotAudited: ON CONFLICT DO NOTHING initializer for service_code_sequences.",
        ["Sankrav.Retail.Infrastructure/Repositories/PurchaseOrderSequenceRepository.cs::GetOrCreateByShopAndYearAsync"] =
            "NotAudited: ON CONFLICT DO NOTHING initializer for purchase_order_sequences.",
        ["Sankrav.Retail.Infrastructure/Repositories/PurchaseOrderReceiptSequenceRepository.cs::GetOrCreateByShopAndYearAsync"] =
            "NotAudited: ON CONFLICT DO NOTHING initializer for purchase_order_receipt_sequences.",
        ["Sankrav.Retail.Infrastructure/Services/Invoicing/InvoiceNumberAllocator.cs::EnsureAndLockSequenceAsync"] =
            "NotAudited: ON CONFLICT DO NOTHING initializer for invoice_sequences.",
        ["Sankrav.Retail.Infrastructure/Services/Operations/FinancialOperationExecutor.cs::ExecuteAsync"] =
            "NotAudited: Idempotency operation_receipts reservation and completion.",
        ["Sankrav.Retail.Infrastructure/Repositories/PaymentReceiptRepository.cs::LockPartyAndTargetsAsync"] =
            "NotAudited: No-op UPDATE row lock (col = col) on supplier_bills and purchase_receipt_values.",
        ["Sankrav.Retail.Infrastructure/Services/SupplierBills/SupplierBillLock.cs::LockBillsAsync"] =
            "NotAudited: No-op UPDATE row lock (col = col) on supplier_bills.",
        ["Sankrav.Retail.Infrastructure/Services/SupplierBills/SupplierBillLock.cs::LockLotsAsync"] =
            "NotAudited: No-op UPDATE row lock (col = col) on purchase_receipt_values.",

        // Derived GSTR-2B matches, offline submission intake, and review evidence
        ["Sankrav.Retail.Infrastructure/Repositories/Gstr2bRepository.cs::ReplaceMatchesAsync"] =
            "Audited at root: Replaces derived gstr2b_matches during GSTR-2B import/rematch (slice 2c).",
        ["Sankrav.Retail.Infrastructure/Repositories/OfflineSubmissionRepository.cs::RecordAsync"] =
            "Audited at root: Idempotent offline_submissions intake CTE (slice 2b).",
        ["Sankrav.Retail.Infrastructure/Repositories/LicenseHistoryReviewObservationRepository.cs::RecordAsync"] =
            "NotAudited: Immutable offline licence history review evidence row.",

        // Licensing and billing transport/consent/inbox/outbox/replay stores
        ["Sankrav.Retail.Infrastructure/Repositories/ShopRepository.Registrations.cs::PublishRegistrationAsync"] =
            "NotAudited: Licensing shop_registrations and shop_registration_outbox projection.",
        ["Sankrav.Retail.Infrastructure/Repositories/ShopRepository.Registrations.cs::ReserveAsync"] =
            "NotAudited: Licensing shop_registrations seed row.",
        ["Sankrav.Retail.Infrastructure/Licensing/CoverageExceptionActivationGate.cs::RecordAsync"] =
            "NotAudited: Licensing coverage exception activation receipt.",
        ["Sankrav.Retail.Infrastructure/Licensing/EntitlementProjectionStore.Inbox.cs::ConsumeAsync"] =
            "NotAudited: Signed request replay-protection cache.",
        ["Sankrav.Retail.Infrastructure/Licensing/EntitlementProjectionStore.cs::ReplayPriorAsync"] =
            "NotAudited: Licensing entitlement_outbox retry scheduling.",
        ["Sankrav.Retail.Infrastructure/Licensing/EntitlementProjectionStore.Inbox.cs::ReserveInboxAsync"] =
            "NotAudited: Licensing entitlement_snapshot_inbox idempotency receipt.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantCapacityReservationStore.cs::DecideAsync"] =
            "NotAudited: Licensing capacity reservation receipts and applied_shop_capacity projection.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantCapacityReservationStore.cs::ReceiveAsync"] =
            "NotAudited: Licensing entitlement_outbox refresh scheduling.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantCoverageExceptionReceiver.cs::DecideAsync"] =
            "NotAudited: Licensing coverage exception decision and cutoff inbox.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantCoverageExceptionReceiver.cs::ReceiveAsync"] =
            "NotAudited: Licensing entitlement_outbox refresh scheduling.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantCoverageTransferReceiver.cs::ReceiveAsync"] =
            "NotAudited: Licensing entitlement_outbox refresh scheduling.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantCoverageTransferReceiver.cs::RecordAsync"] =
            "NotAudited: Licensing transfer decision inbox.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantEntitlementDelivery.cs::QueueAsync"] =
            "NotAudited: Licensing entitlement_reconciliation_requests schedule.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantReductionReservationStore.cs::DecideAsync"] =
            "NotAudited: Licensing reduction reservation receipts and applied_shop_reductions projection.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantReductionReservationStore.cs::ReceiveReservationAsync"] =
            "NotAudited: Licensing entitlement_outbox refresh scheduling.",
        ["Sankrav.Retail.Infrastructure/Licensing/MerchantReductionReservationStore.cs::SaveManifestPageAsync"] =
            "NotAudited: Licensing reduction manifest page and shop inbox.",
        ["Sankrav.Retail.Infrastructure/Licensing/OfflineLicenceEvidenceStore.cs::RetainKeyAsync"] =
            "NotAudited: Offline licence public verification key cache.",
        ["Sankrav.Retail.Infrastructure/Licensing/OfflineLicenceEvidenceStore.cs::TryInsertPermitAsync"] =
            "NotAudited: Offline licence permit cache.",
        ["Sankrav.Retail.Infrastructure/Licensing/ReplacementActivationGate.cs::RecordAsync"] =
            "NotAudited: Licensing coverage replacement activation receipt.",
        ["Sankrav.Retail.Infrastructure/Licensing/ShopEnforcementActivationSweep.cs::ActivateOneAsync"] =
            "NotAudited: Licensing reconciliation check schedule.",
        ["Sankrav.Retail.Infrastructure/Licensing/ShopRegistrationDelivery.cs::ClaimAsync"] =
            "NotAudited: Licensing shop_registration_outbox lease claim.",
        ["Sankrav.Retail.Infrastructure/Licensing/ShopRegistrationDelivery.cs::FinishAsync"] =
            "NotAudited: Licensing shop_registration_outbox delivery outcome.",
        ["Sankrav.Retail.Infrastructure/Licensing/SlotActivationGate.cs::RecordAsync"] =
            "NotAudited: Licensing coverage slot activation receipt.",
        ["Sankrav.Retail.Infrastructure/Billing/CoverageSlotConsentStore.cs::SaveAsync"] =
            "NotAudited: Billing consent idempotency receipt.",
        ["Sankrav.Retail.Infrastructure/Billing/MerchantClosureConsentStore.Confirm.cs::InsertConsentAsync"] =
            "NotAudited: Billing closure consent idempotency receipt.",
        ["Sankrav.Retail.Infrastructure/Billing/MerchantClosureConsentStore.Validation.cs::ConsumeValidationAsync"] =
            "NotAudited: Signed request replay-protection cache.",
        ["Sankrav.Retail.Infrastructure/Billing/ReplacementConsentStore.cs::SaveAsync"] =
            "NotAudited: Billing replacement consent idempotency receipt.",
        ["Sankrav.Retail.Infrastructure/Billing/ShopAffiliationDelivery.cs::DeliverAsync"] =
            "NotAudited: Billing affiliation delivery receipt.",
        ["Sankrav.Retail.Infrastructure/Billing/TrialActivationDelivery.cs::DeliverAsync"] =
            "NotAudited: Billing trial activation delivery receipt.",
    };

    [Fact]
    public void EveryBulkOrRawSqlWriteCall_IsExplicitlyClassifiedInAllowlist()
    {
        var merchantSrc = Path.Combine(FindRepoRoot(), "src/backend/sankrav-retail");
        var migrationsDir = $"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}";
        var objDir = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        var binDir = $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}";

        var sources = Directory.GetFiles(merchantSrc, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains(migrationsDir, StringComparison.Ordinal))
            .Where(path => !path.Contains(objDir, StringComparison.Ordinal))
            .Where(path => !path.Contains(binDir, StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(path => (Path: Path.GetRelativePath(merchantSrc, path).Replace('\\', '/'), Content: File.ReadAllText(path)))
            .ToArray();

        var discovered = FindBulkAndSqlWriteSites(sources);

        var unclassified = discovered.Except(BulkWriteAllowlist.Keys, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
        var stale = BulkWriteAllowlist.Keys.Except(discovered, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(
            unclassified.Count == 0,
            "Unclassified ExecuteUpdate/ExecuteDelete/SQL-write call sites (must be audited or explicitly allowlisted):\n"
            + string.Join("\n", unclassified));
        Assert.True(
            stale.Count == 0,
            "Stale entries in BulkWriteAllowlist (update allowlist when removing bulk writes):\n"
            + string.Join("\n", stale));
        Assert.All(BulkWriteAllowlist.Values, reason => Assert.False(string.IsNullOrWhiteSpace(reason)));
    }

    [Fact]
    public void BulkWriteSqlVerbGuard_CatchesUnlistedWritesAndIgnoresReadOnlySql()
    {
        const string sample = """
            public sealed class SampleRepo
            {
                public Task BulkUpdate() => db.Items.ExecuteUpdateAsync(s => s);
                public Task BulkDelete() => db.Items.ExecuteDeleteAsync();
                public Task DirectInsert() => db.Database.ExecuteSqlAsync($"INSERT INTO items VALUES (1)");
                public Task CteInsert() => db.Database.ExecuteSqlAsync($"WITH x AS (SELECT 1) INSERT INTO items SELECT * FROM x");
                public Task DirectDelete() => db.Database.ExecuteSqlRawAsync("DELETE FROM items WHERE id = 1");
                public Task DynamicSql(string sql) => db.Database.ExecuteSqlRawAsync(sql);
                public Task ReadLock() => db.Items.FromSql($"SELECT * FROM items FOR UPDATE");
                public Task SetConfig() => db.Database.ExecuteSqlAsync($"SELECT set_config('lock_timeout', '5s', true)");
                public Task ReadOnlyTx() => db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");
                public Task RecursiveRead() => db.Items.FromSql($"WITH RECURSIVE r AS (SELECT 1) SELECT * FROM r");
            }
            """;

        var sites = FindBulkAndSqlWriteSites([("SampleRepo.cs", sample)]);

        Assert.Contains("SampleRepo.cs::BulkUpdate", sites);
        Assert.Contains("SampleRepo.cs::BulkDelete", sites);
        Assert.Contains("SampleRepo.cs::DirectInsert", sites);
        Assert.Contains("SampleRepo.cs::CteInsert", sites);
        Assert.Contains("SampleRepo.cs::DirectDelete", sites);
        Assert.Contains("SampleRepo.cs::DynamicSql", sites);

        Assert.DoesNotContain("SampleRepo.cs::ReadLock", sites);
        Assert.DoesNotContain("SampleRepo.cs::SetConfig", sites);
        Assert.DoesNotContain("SampleRepo.cs::ReadOnlyTx", sites);
        Assert.DoesNotContain("SampleRepo.cs::RecursiveRead", sites);
    }

    private static HashSet<string> FindBulkAndSqlWriteSites(IReadOnlyList<(string Path, string Content)> sources)
    {
        var sites = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (path, content) in sources)
        {
            var root = CSharpSyntaxTree.ParseText(content).GetCompilationUnitRoot();
            foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var methodName = ExtractInvokedMethodName(invocation);
                if (methodName is null)
                {
                    continue;
                }

                var isWrite = BulkMutationMethods.Contains(methodName)
                    || (RawSqlMethods.Contains(methodName) && IsSqlWriteInvocation(invocation));

                if (!isWrite)
                {
                    continue;
                }

                var owner = FindEnclosingMemberName(invocation);
                sites.Add($"{path}::{owner}");
            }
        }

        return sites;
    }

    private static bool IsSqlWriteInvocation(InvocationExpressionSyntax invocation)
    {
        var firstArg = invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression;
        if (firstArg is null)
        {
            return false;
        }

        var sqlText = TryExtractLiteralSql(firstArg);
        if (sqlText is null)
        {
            // Non-literal SQL cannot be proven read-only; fail closed and require allowlist review.
            return true;
        }

        var trimmed = LeadingSqlCommentsRegex().Replace(sqlText, string.Empty).TrimStart();
        if (LeadingWriteVerbRegex().IsMatch(trimmed))
        {
            return true;
        }

        return LeadingWithRegex().IsMatch(trimmed) && CteWriteVerbRegex().IsMatch(trimmed);
    }

    private static string? TryExtractLiteralSql(ExpressionSyntax expression) =>
        expression switch
        {
            LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) =>
                literal.Token.ValueText,
            InterpolatedStringExpressionSyntax interpolated =>
                ExtractInterpolatedText(interpolated),
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression) =>
                TryExtractLiteralSql(binary.Left) is { } left && TryExtractLiteralSql(binary.Right) is { } right
                    ? left + right
                    : null,
            _ => null,
        };

    private static string ExtractInterpolatedText(InterpolatedStringExpressionSyntax interpolated)
    {
        var sb = new StringBuilder();
        foreach (var content in interpolated.Contents)
        {
            if (content is InterpolatedStringTextSyntax text)
            {
                sb.Append(text.TextToken.ValueText);
            }
            else
            {
                sb.Append(" {param} ");
            }
        }

        return sb.ToString();
    }

    private static string? ExtractInvokedMethodName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
            IdentifierNameSyntax identifier => identifier.Identifier.Text,
            GenericNameSyntax generic => generic.Identifier.Text,
            _ => null,
        };

    private static string FindEnclosingMemberName(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is MethodDeclarationSyntax method)
            {
                return method.Identifier.Text;
            }

            if (current is LocalFunctionStatementSyntax local)
            {
                return local.Identifier.Text;
            }

            if (current is ConstructorDeclarationSyntax ctor)
            {
                return ctor.Identifier.Text;
            }
        }

        return "<top-level>";
    }

    [GeneratedRegex(@"^(?:\s|--[^\n]*\n|/\*[\s\S]*?\*/)+", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingSqlCommentsRegex();

    [GeneratedRegex(@"^(?:INSERT|UPDATE|DELETE|MERGE|TRUNCATE)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingWriteVerbRegex();

    [GeneratedRegex(@"^WITH\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingWithRegex();

    [GeneratedRegex(
        @"\b(?:INSERT\s+INTO|UPDATE\s+\S+\s+SET|DELETE\s+FROM|MERGE\s+INTO)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CteWriteVerbRegex();
}

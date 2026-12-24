using Sankrav.Retail.Application.Common.Licensing;
using Microsoft.EntityFrameworkCore;
using static Sankrav.Retail.Application.Common.Licensing.LicenceOutcome;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class LicenceActionFenceLicensingTests
{
    public sealed partial class PostgreSql
    {
        [Theory]
        [InlineData("Paid", "exception", "Licence.Expired")]
        [InlineData("Paid", "transfer", "Licence.Expired")]
        [InlineData("Trial", "exception", null)]
        [InlineData("Trial", "transfer", null)]
        public async Task Coverage_cutoff_ends_only_a_paid_term(string basis, string cutoffKind, string? refusal)
        {
            var binding = await SeedAsync();
            await using var projection = CreateDb();
            await ApplyAsync(projection, binding, 1, "Unrestricted");
            await using var owner = CreateDb(owner: true);
            await SetHeadAsync(owner, binding, basis, """{"shop":{}}""");
            await using var db = CreateDb();
            Assert.Null(await ReadRefusalAsync(db, binding.ShopId));

            var now = _clock.GetUtcNow();
            var coverage = new CoverageBinding(binding.ShopId, binding.AccountId, binding.RequestId);
            if (cutoffKind == "exception")
            {
                await CoverageCutoffSeeds.SeedExceptionAsync(owner, coverage, binding.TermId, now, now);
            }
            else
            {
                await CoverageCutoffSeeds.SeedPreparedTransferAsync(owner, coverage, now, now);
            }

            Assert.Equal(refusal, await ReadRefusalAsync(db, binding.ShopId));
        }

        [Theory]
        [InlineData("Paid", """{"shop":{"replacementId":"6f0d3c1e-52c1-4a52-9f43-0d7c1f6f7a11"}}""", "Licence.PendingActivation")]
        [InlineData("Trial", """{"shop":{"replacementId":"6f0d3c1e-52c1-4a52-9f43-0d7c1f6f7a11"}}""", null)]
        [InlineData("Paid", IncomingPaidHead, "Licence.PendingActivation")]
        [InlineData("Trial", IncomingPaidHead, "Licence.PendingActivation")]
        [InlineData("Paid", OutgoingHead, null)]
        public async Task Signed_head_that_awaits_activation_keeps_trading_pending(string basis, string payload, string? refusal)
        {
            var binding = await SeedAsync();
            await using var projection = CreateDb();
            await ApplyAsync(projection, binding, 1, "Unrestricted");
            await using var owner = CreateDb(owner: true);
            await SetHeadAsync(owner, binding, basis, payload);
            await using var db = CreateDb();

            Assert.Equal(refusal, await ReadRefusalAsync(db, binding.ShopId));
        }

        private const string IncomingPaidHead = """
            {"shop":{"replacementExceptionId":"0b8a4c52-7d0e-4f0b-8a53-3a7f2f1c9d22","replacementExceptionLeg":"IncomingPaid"}}
            """;

        private const string OutgoingHead = """
            {"shop":{"replacementExceptionId":"0b8a4c52-7d0e-4f0b-8a53-3a7f2f1c9d22","replacementExceptionLeg":"Outgoing"}}
            """;

        private async Task<string?> ReadRefusalAsync(Infrastructure.Data.ApplicationDbContext db, Guid shop)
        {
            await using var tx = await BeginScopedAsync(db, shop);
            var decision = (await EnterAsync(db, shop)).Value.Decision;
            Assert.Equal(decision.OperatingRefusal is null ? Allowed : Blocked, decision.Outcome);
            return decision.OperatingRefusal?.Code;
        }

        // Recorded evidence cannot be changed, so the head moves to a copy that carries the wanted payload.
        private static async Task SetHeadAsync(
            Infrastructure.Data.ApplicationDbContext owner,
            Binding binding,
            string basis,
            string payload)
        {
            var evidence = Guid.NewGuid();
            await owner.Database.ExecuteSqlAsync($"""
                INSERT INTO public.license_grant_evidence
                SELECT (jsonb_populate_record(e, jsonb_build_object('event_id', {evidence},
                    'payload', convert_to({payload}, 'UTF8')))).*
                FROM public.license_grant_evidence e
                JOIN public.shop_license_states s ON s.evidence_id = e.event_id
                WHERE s.shop_id = {binding.ShopId}
                """, Ct);
            Assert.Equal(1, await owner.Database.ExecuteSqlAsync($"""
                UPDATE public.shop_license_states SET evidence_id = {evidence}, basis = {basis} WHERE shop_id = {binding.ShopId}
                """, Ct));
        }
    }
}

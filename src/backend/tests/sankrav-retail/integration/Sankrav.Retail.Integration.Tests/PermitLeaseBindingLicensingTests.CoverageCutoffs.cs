namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// An offline permit never runs past the instant its grant's coverage leaves the binding: a prepared coverage
/// transfer, or a coverage exception cutoff on the term the grant was captured under.
/// </summary>
public sealed partial class PermitLeaseBindingLicensingTests
{
    [Theory]
    [InlineData("exception")]
    [InlineData("transfer")]
    public async Task Permit_is_refused_when_it_would_outlast_a_coverage_cutoff(string cutoffKind)
    {
        var verified = At("2026-11-20T12:00:00Z");
        using var host = CreateHost();
        await host.InitializeAsync();
        using var client = CreateClient(host);
        var actor = await OpenShopAsync(client, verified, verified.AddDays(30));

        _clock.Now = verified.AddHours(1);
        var lease = await ReserveHttpAsync(client);
        var leaseId = lease.GetProperty("leaseId").GetGuid();
        var grantId = RequireLicenceEvidence(lease).GetProperty("grantId").GetGuid();
        // A head the licence fence does not shorten for these cutoffs: a later term, or a basis other than Paid.
        if (cutoffKind == "exception")
        {
            await ApplyAsync(actor.Binding, verified.AddDays(30), revision: 2, term: Guid.NewGuid());
        }
        else
        {
            await ApplyAsync(actor.Binding, verified.AddDays(30), revision: 2, basis: "Trial");
        }

        var cutoffAt = _clock.Now.AddMinutes(30);
        var before = (await StreamSnapshotHttpAsync(client, BoundStreamUrl(leaseId, grantId, Device)))
            .RequirePermitImmediatelyBeforeComplete();
        Assert.Equal("issued", before.GetProperty("status").GetString());
        Assert.True(before.GetProperty("validUntil").GetDateTimeOffset() > cutoffAt);

        if (cutoffKind == "exception")
        {
            await SeedExceptionCutoffAsync(actor.Binding, cutoffAt);
        }
        else
        {
            await SeedPreparedTransferAsync(actor.Binding, cutoffAt);
        }

        _clock.Now = _clock.Now.AddMinutes(1);
        var evidence = await EvidenceAsync(actor.Shop);
        var refused = (await StreamSnapshotHttpAsync(client, BoundStreamUrl(leaseId, grantId, Device)))
            .RequirePermitImmediatelyBeforeComplete();

        Assert.Equal(("refused", "OfflinePermit.CoverageCutoff"),
            (refused.GetProperty("status").GetString(), refused.GetProperty("refusalCode").GetString()));
        Assert.Equal(evidence, await EvidenceAsync(actor.Shop));
    }

    // The grant was captured under the binding's original term; the cutoff ends that term for this shop.
    private async Task SeedExceptionCutoffAsync(Binding binding, DateTimeOffset cutoffAt)
    {
        await using var db = Open(Migrator);
        var coverage = new CoverageBinding(binding.Shop, binding.Account, binding.Request);
        await CoverageCutoffSeeds.SeedExceptionAsync(db, coverage, binding.Term, cutoffAt, _clock.Now);
    }

    private async Task SeedPreparedTransferAsync(Binding binding, DateTimeOffset cutoverAt)
    {
        await using var db = Open(Migrator);
        var coverage = new CoverageBinding(binding.Shop, binding.Account, binding.Request);
        await CoverageCutoffSeeds.SeedPreparedTransferAsync(db, coverage, cutoverAt, _clock.Now);
    }
}

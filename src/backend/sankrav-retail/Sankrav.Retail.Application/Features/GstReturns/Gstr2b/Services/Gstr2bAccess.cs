using ErrorOr;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Shops.GstFilingProfile;
using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.Policies;
using Sankrav.Retail.Domain.ValueObjects;
using AppErrors = Sankrav.Retail.Application.Common.Errors.Errors;

namespace Sankrav.Retail.Application.Features.GstReturns.Gstr2b.Services;

public sealed class Gstr2bAccess(
    IShopRepository shops,
    ILiveSessionAuthority sessions,
    IGstFilingProfileReader filingProfiles)
{
    internal async Task<Error?> CheckActorAsync(Guid shop, Guid actor, SessionClaims? session, CancellationToken ct)
    {
        if (await sessions.SessionDenialAsync(session, actor, shop, ct) is { } denial)
        {
            return denial;
        }

        return await shops.GetActiveRoleAsync(actor, shop, ct) is ShopRole.Owner or ShopRole.Manager
            ? null
            : AppErrors.GstReturn.OwnerOrManagerRequired;
    }

    internal async Task<ErrorOr<Gstr2bShop>> ReadShopAsync(Guid shopId, CancellationToken ct)
    {
        var shop = await shops.GetCurrentForSetupAsync(shopId, ct);
        if (shop is null)
        {
            return AppErrors.Shop.ShopNotFound;
        }

        var gstin = shop.TaxRegime == TaxRegime.Regular ? Gstin.Normalize(shop.GstNumber) : null;
        if (gstin is null || !Gstin.IsValid(gstin))
        {
            return AppErrors.Gstr2b.ShopNotRegistered;
        }

        return new Gstr2bShop(shop.Id, gstin, shop.BusinessTimeZoneId);
    }

    internal async Task<GstReturnPeriodKey> FilingKeyAsync(Gstr2bShop shop, GstReturnMonth month, CancellationToken ct)
    {
        var profile = await filingProfiles.InForceOnAsync(shop.ShopId, month.FirstDay, ct);
        var frequency = profile?.FilingFrequency ?? GstFilingFrequency.Monthly;
        var kind = GstReturnPeriodRules.PeriodKindFor(GstReturnType.Gstr3b, frequency);
        var start = kind == GstPeriodKind.Quarter ? GstReturnPeriodRules.QuarterStartOf(month.FirstDay) : month.FirstDay;
        return new GstReturnPeriodKey(
            shop.ShopId, shop.Gstin, GstReturnType.Gstr3b, kind, start, GstReturnPeriodRules.PeriodEndOf(kind, start));
    }
}

internal sealed record Gstr2bShop(Guid ShopId, string Gstin, string TimeZoneId)
{
    public Gstr2bPeriodKey Period(GstReturnMonth month) => new(ShopId, Gstin, month);
}

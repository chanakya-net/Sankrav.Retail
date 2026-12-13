using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Registrations;

public sealed class ReceiveShopRegistrationCommandHandler(IShopRegistrationInbox inbox)
{
    public async Task<ErrorOr<ShopRegistrationReceiptV1>> Handle(ReceiveShopRegistrationCommand message, CancellationToken ct)
    {
        var (shop, digest) = message;
        var receipt = await inbox.ReceiveAsync(shop, digest, ct);
        if (receipt is null)
        {
            return Errors.ShopRegistration.Conflict;
        }

        return receipt;
    }
}

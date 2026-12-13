using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.Shops.Commands.UpdateShopBankDetails;

public sealed record UpdateShopBankDetailsCommand(
    Guid UserId,
    Guid ShopId,
    string? BankName,
    string? AccountNumber,
    string? AccountType,
    string? IfscCode,
    string? AccountHolderName)
{
    public SessionClaims? Session { get; init; }
}

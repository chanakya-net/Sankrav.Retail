using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.BankAccounts.Commands.UpdateBankAccount;

public sealed record UpdateBankAccountCommand(
    Guid Id,
    Guid ShopId,
    string? BankName,
    string? AccountNumber,
    string? AccountType,
    string? IfscCode,
    string? AccountHolderName)
{
    public SessionClaims? Session { get; init; }
}

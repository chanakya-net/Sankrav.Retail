using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.BankAccounts.Commands.AddBankAccount;

public sealed record AddBankAccountCommand(
    Guid ShopId,
    string? BankName,
    string? AccountNumber,
    string? AccountType,
    string? IfscCode,
    string? AccountHolderName)
{
    public SessionClaims? Session { get; init; }
}

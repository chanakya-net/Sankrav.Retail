using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.BankAccounts.Commands.DeleteBankAccount;

public sealed record DeleteBankAccountCommand(Guid Id, Guid ShopId)
{
    public SessionClaims? Session { get; init; }
}

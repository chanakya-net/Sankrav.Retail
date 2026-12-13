using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.BankAccounts.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.BankAccounts.Queries.GetBankAccounts;

public sealed class GetBankAccountsQueryHandler(
    IBankAccountRepository bankAccountRepository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<IReadOnlyList<BankAccountDto>>> HandleAsync(GetBankAccountsQuery query, CancellationToken cancellationToken)
    {
        var bankAccounts = await bankAccountRepository.GetByShopIdAsync(query.ShopId, cancellationToken);

        return bankAccounts.Select(ba => new BankAccountDto(
            ba.Id,
            ba.BankName,
            ba.AccountNumber,
            ba.AccountType?.ToString(),
            ba.IfscCode,
            ba.AccountHolderName)).ToList();
    }
#pragma warning restore CA1062
}

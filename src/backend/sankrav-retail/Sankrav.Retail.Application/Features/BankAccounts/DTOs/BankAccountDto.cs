using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Application.Features.BankAccounts.DTOs;

public sealed record BankAccountDto(
    Guid Id,
    string BankName,
    string AccountNumber,
    string? AccountType,
    string? IfscCode,
    string? AccountHolderName)
{
    internal static BankAccountDto From(BankAccount bankAccount) =>
        new(
            bankAccount.Id,
            bankAccount.BankName,
            bankAccount.AccountNumber,
            bankAccount.AccountType?.ToString(),
            bankAccount.IfscCode,
            bankAccount.AccountHolderName);
}

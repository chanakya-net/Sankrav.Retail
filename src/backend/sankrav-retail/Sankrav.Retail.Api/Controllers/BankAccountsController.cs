using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Application.Features.BankAccounts.Commands.AddBankAccount;
using Sankrav.Retail.Application.Features.BankAccounts.Commands.DeleteBankAccount;
using Sankrav.Retail.Application.Features.BankAccounts.Commands.UpdateBankAccount;
using Sankrav.Retail.Application.Features.BankAccounts.DTOs;
using Sankrav.Retail.Application.Features.BankAccounts.Queries.GetBankAccounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/bank-accounts")]
[Authorize]
public sealed class BankAccountsController : AuthenticatedControllerBase
{
    public BankAccountsController(IMessageBus bus) : base(bus)
    {
    }

    [HttpGet]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetBankAccounts(CancellationToken cancellationToken)
    {
        var shop = CheckShop();
        if (shop is not null)
        {
            return shop;
        }

        var result = await Bus.InvokeAsync<ErrorOr<IReadOnlyList<BankAccountDto>>>(
            new GetBankAccountsQuery(ActiveShopId!.Value),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost]
    [Authorize(Policy = "OwnerOnly")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource]
    public async Task<IActionResult> AddBankAccount([FromBody] AddBankAccountRequest request, CancellationToken cancellationToken)
    {
        var shop = CheckShop();
        if (shop is not null)
        {
            return shop;
        }

        var result = await Bus.InvokeAsync<ErrorOr<BankAccountDto>>(
            new AddBankAccountCommand(
                ActiveShopId!.Value,
                request.BankName,
                request.AccountNumber,
                request.AccountType,
                request.IfscCode,
                request.AccountHolderName)
            { Session = SessionClaims.TryRead(User) },
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "OwnerOnly")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource]
    public async Task<IActionResult> UpdateBankAccount(
        Guid id,
        [FromBody] UpdateBankAccountRequest request,
        CancellationToken cancellationToken)
    {
        var shop = CheckShop();
        if (shop is not null)
        {
            return shop;
        }

        var result = await Bus.InvokeAsync<ErrorOr<BankAccountDto>>(
            new UpdateBankAccountCommand(
                id,
                ActiveShopId!.Value,
                request.BankName,
                request.AccountNumber,
                request.AccountType,
                request.IfscCode,
                request.AccountHolderName)
            { Session = SessionClaims.TryRead(User) },
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "OwnerOnly")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource]
    public async Task<IActionResult> DeleteBankAccount(Guid id, CancellationToken cancellationToken)
    {
        var shop = CheckShop();
        if (shop is not null)
        {
            return shop;
        }

        var result = await Bus.InvokeAsync<ErrorOr<Deleted>>(
            new DeleteBankAccountCommand(id, ActiveShopId!.Value) { Session = SessionClaims.TryRead(User) },
            cancellationToken);

        return result.ToActionResult(_ => NoContent());
    }
}

public sealed record AddBankAccountRequest(
    string? BankName,
    string? AccountNumber,
    string? AccountType,
    string? IfscCode,
    string? AccountHolderName);

public sealed record UpdateBankAccountRequest(
    string? BankName,
    string? AccountNumber,
    string? AccountType,
    string? IfscCode,
    string? AccountHolderName);

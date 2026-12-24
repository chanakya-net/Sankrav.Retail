using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.ReadModels;
using Sankrav.Retail.Application.Features.Customers.Queries.GetCustomer;
using Sankrav.Retail.Application.Features.Customers.Queries.GetCustomerDirectory;
using Sankrav.Retail.Application.Features.Tills;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Filters.Audit;
using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Application.Features.Customers.Commands.AddCustomer;
using Sankrav.Retail.Application.Features.Customers.Commands.EditCustomer;
using Sankrav.Retail.Application.Features.Customers.Commands.RecordCustomerPayment;
using Sankrav.Retail.Application.Features.Customers.DTOs;
using Sankrav.Retail.Application.Features.Customers.Queries.GetCustomerAccount;
using Sankrav.Retail.Application.Features.Customers.Queries.GetCustomerCredit;
using Sankrav.Retail.Application.Features.Customers.Queries.GetCustomers;
using Sankrav.Retail.Application.Features.Customers.Queries.SearchCustomers;
using Sankrav.Retail.Application.Features.Payments.DTOs;
using Sankrav.Retail.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize]
public sealed class CustomersController : AuthenticatedControllerBase
{
    public CustomersController(IMessageBus bus) : base(bus)
    {
    }

    [HttpGet]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetCustomers(CancellationToken cancellationToken)
    {
        if (CheckShop() is { } shop)
        {
            return shop;
        }

        var result = await Bus.InvokeAsync<ErrorOr<IReadOnlyList<CustomerDto>>>(
            new GetCustomersQuery(ActiveShopId!.Value),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

    [HttpGet("directory")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetDirectory([FromQuery] string? search, [FromQuery] string status = "all",
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (CheckShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerDirectoryDto>>(
            new GetCustomerDirectoryQuery(
                ActiveShopId!.Value,
                new PartyDirectoryQuery(search, status, pageNumber, pageSize)), cancellationToken);
        return result.ToActionResult(Ok);
    }

    [HttpGet("search")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> Search([FromQuery] string? search, CancellationToken cancellationToken)
    {
        if (CheckShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerSearchDto>>(
            new SearchCustomersQuery(ActiveShopId!.Value, search), cancellationToken);
        return result.ToActionResult(Ok);
    }

    [HttpGet("{customerId:guid}")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetById(Guid customerId, CancellationToken cancellationToken)
    {
        if (CheckShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerDto>>(
            new GetCustomerQuery(ActiveShopId!.Value, customerId), cancellationToken);
        return result.ToActionResult(Ok);
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource(CheckRecovery = true)]
    public async Task<IActionResult> AddCustomer([FromBody] AddCustomerRequest request, CancellationToken cancellationToken)
    {
        if (CheckShop() is { } shop)
        {
            return shop;
        }

        var session = SessionClaims.TryRead(User);
        if (session is null)
        {
            return Unauthorized();
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerDto>>(
            new AddCustomerCommand(
                session,
                request.Name,
                request.PhoneNumber,
                request.Address,
                request.IsActive,
                request.CreditLimit,
                request.CreditPolicyMode,
                request.Gstin,
                request.StateCode,
                request.CreditTermsDays,
                request.RegistrationType,
                request.Uin,
                request.GstLookupId,
                request.AlsoAddAsSupplier,
                request.SupplierCity,
                request.SupplierPin),
            cancellationToken);

        return result.ToActionResult(customer => CreatedAtAction(nameof(GetCustomers), customer));
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPut("{customerId:guid}")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<IActionResult> EditCustomer(
        Guid customerId,
        [FromBody] EditCustomerRequest request,
        CancellationToken cancellationToken)
    {
        if (CheckShop() is { } shop)
        {
            return shop;
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerDto>>(
            new EditCustomerCommand(
                ActiveShopId!.Value,
                customerId,
                request.Name,
                request.PhoneNumber,
                request.Address,
                request.IsActive,
                request.CreditLimit,
                request.CreditPolicyMode,
                SessionClaims.TryRead(User),
                request.Gstin,
                request.StateCode,
                request.CreditTermsDays,
                UserId,
                request.RegistrationType,
                request.Uin),
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062

    [HttpGet("{customerId:guid}/account")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.History)]
    [AuditedRead(
        AuditActions.ReportViewed,
        "CustomerAccount",
        EntityIdRouteKey = "customerId",
        ReportKind = "CustomerAccount")]
    public async Task<IActionResult> GetCustomerAccount(
        Guid customerId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerAccountDto>>(
            new GetCustomerAccountQuery(UserId!.Value, ActiveShopId!.Value, customerId, from, to),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

    /// <summary>The checkout's credit preview for a customer: policy, limit, balance and what is available.</summary>
    [HttpGet("{customerId:guid}/credit")]
    [Authorize(Policy = "OwnerManagerOrStaff")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetCustomerCredit(Guid customerId, CancellationToken cancellationToken)
    {
        if (CheckShop() is { } shop)
        {
            return shop;
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerCreditStatusDto>>(
            new GetCustomerCreditQuery(ActiveShopId!.Value, customerId),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("{customerId:guid}/payments")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.DueSettlement)]
    public async Task<IActionResult> RecordPayment(
        Guid customerId,
        [FromBody] RecordCustomerPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<CustomerLedgerEntryDto>>(
            new RecordCustomerPaymentCommand(
                UserId!.Value,
                ActiveShopId!.Value,
                customerId,
                request.Amount,
                request.PaymentDate,
                request.Notes,
                request.OperationKey ?? string.Empty,
                request.Method,
                request.BankAccountId,
                request.ExternalReference,
                request.Allocations, request.Till),
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062
}

/// <param name="CreditPolicyMode">Required; a request without one is refused as invalid.</param>
public sealed record AddCustomerRequest(
    string Name,
    string PhoneNumber,
    string? Address,
    bool IsActive,
    CreditPolicyMode CreditPolicyMode,
    decimal CreditLimit = 0m,
    string? Gstin = null,
    string? StateCode = null,
    int? CreditTermsDays = null,
    CustomerRegistrationType? RegistrationType = null,
    string? Uin = null,
    Guid? GstLookupId = null,
    bool AlsoAddAsSupplier = false,
    string? SupplierCity = null,
    string? SupplierPin = null);

/// <summary>Replaces the customer's details: an absent GSTIN, state or terms records none.</summary>
/// <param name="CreditPolicyMode">Required; a request without one is refused as invalid.</param>
public sealed record EditCustomerRequest(
    string Name,
    string PhoneNumber,
    string? Address,
    bool IsActive,
    decimal CreditLimit,
    CreditPolicyMode CreditPolicyMode,
    string? Gstin = null,
    string? StateCode = null,
    int? CreditTermsDays = null,
    CustomerRegistrationType? RegistrationType = null,
    string? Uin = null);

/// <param name="OperationKey">
/// Required durable identity of this payment. A retry with the same key replays the committed result.
/// </param>
public sealed record RecordCustomerPaymentRequest(
    decimal Amount,
    DateOnly PaymentDate,
    string? Notes,
    string? OperationKey,
    ReceiptTenderMethod? Method = null,
    Guid? BankAccountId = null,
    string? ExternalReference = null,
    IReadOnlyList<PaymentAllocationRequest>? Allocations = null, TillPostingContext? Till = null);

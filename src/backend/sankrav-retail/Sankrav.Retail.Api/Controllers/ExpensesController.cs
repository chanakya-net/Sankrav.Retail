using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Domain.Enums;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Application.Features.Expenses.Commands.CorrectExpense;
using Sankrav.Retail.Application.Features.Expenses.Commands.RecordExpense;
using Sankrav.Retail.Application.Features.Expenses.DTOs;
using Sankrav.Retail.Application.Features.Expenses.Queries.GetExpenseCategories;
using Sankrav.Retail.Application.Features.Expenses.Queries.GetExpenseDetail;
using Sankrav.Retail.Application.Features.Expenses.Queries.GetExpenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/expenses")]
[Authorize]
public sealed class ExpensesController : AuthenticatedControllerBase
{
    public ExpensesController(IMessageBus bus) : base(bus)
    {
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.NewTrading)]
    [SuspensionAtSource(CheckRecovery = true)]
    public async Task<IActionResult> RecordExpense([FromBody] RecordExpenseRequest request, CancellationToken cancellationToken)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<ExpenseDto>>(
            new RecordExpenseCommand(
                UserId!.Value,
                ActiveShopId!.Value,
                request.CategoryName,
                request.Amount,
                request.PaidTo,
                request.Description,
                request.ExpenseDate,
                request.Treatment,
                request.OperationKey,
                request.Till,
                request.TenderLine,
                request.SettlementEvidence,
                request.Gst),
            cancellationToken);

        return result.ToActionResult(sale => CreatedAtAction(nameof(GetExpense), new { id = sale.Id }, sale));
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("{id:guid}/correct")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.SourceCorrection)]
    public async Task<IActionResult> CorrectExpense(
        Guid id,
        [FromBody] CorrectExpenseRequest request,
        CancellationToken cancellationToken)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<ExpenseDto>>(
            new CorrectExpenseCommand(
                UserId!.Value,
                ActiveShopId!.Value,
                id,
                request.CategoryName,
                request.Amount,
                request.PaidTo,
                request.Description,
                request.ExpenseDate,
                request.Treatment,
                request.OperationKey,
                request.Till,
                request.SettlementEvidence,
                request.Gst),
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062

    [HttpGet]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetExpenses(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var query = new GetExpensesQuery(UserId!.Value, ActiveShopId!.Value, search, page, pageSize, status);
        var validation = await new GetExpensesQueryValidator().ValidateAsync(query, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.Errors.Select(failure => Error.Validation(failure.ErrorCode, failure.ErrorMessage))
                .ToList().ToProblemResult();
        }

        var result = await Bus.InvokeAsync<ErrorOr<PaginatedList<ExpenseListItemDto>>>(
            query,
            cancellationToken);

        return result.ToActionResult(Ok);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetExpense(Guid id, CancellationToken cancellationToken)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<ExpenseDto>>(
            new GetExpenseDetailQuery(UserId!.Value, ActiveShopId!.Value, id),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

    [Authorize(Policy = "OwnerOrManager")]
    [HttpGet("categories")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetCategories(CancellationToken cancellationToken)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<IReadOnlyList<ExpenseCategoryDto>>>(
            new GetExpenseCategoriesQuery(UserId!.Value, ActiveShopId!.Value),
            cancellationToken);

        return result.ToActionResult(Ok);
    }
}

public sealed record RecordExpenseRequest(
    string CategoryName,
    decimal Amount,
    string PaidTo,
    string? Description,
    DateOnly ExpenseDate,
    ExpenseTreatment Treatment = ExpenseTreatment.Unclassified,
    string? OperationKey = null,
    TillPostingContext? Till = null,
    TenderLine? TenderLine = null,
    TillSettlementEvidence? SettlementEvidence = null,
    ExpenseGstRequest? Gst = null);

public sealed record CorrectExpenseRequest(
    string CategoryName,
    decimal Amount,
    string PaidTo,
    string? Description,
    DateOnly ExpenseDate,
    ExpenseTreatment? Treatment = null,
    string? OperationKey = null,
    TillPostingContext? Till = null,
    TillSettlementEvidence? SettlementEvidence = null,
    ExpenseGstRequest? Gst = null);

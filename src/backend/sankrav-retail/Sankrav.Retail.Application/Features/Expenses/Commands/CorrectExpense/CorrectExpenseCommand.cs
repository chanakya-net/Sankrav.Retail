using Sankrav.Retail.Application.Features.Expenses.DTOs;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Expenses.Commands.CorrectExpense;

public sealed record CorrectExpenseCommand(
    Guid UserId,
    Guid ShopId,
    Guid OriginalExpenseId,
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

using Sankrav.Retail.Application.Features.Expenses.DTOs;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Expenses.Commands.RecordExpense;

public sealed record RecordExpenseCommand(
    Guid UserId,
    Guid ShopId,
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

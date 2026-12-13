using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Features.SupplierReturns.DTOs;
using static Sankrav.Retail.Application.Common.Operations.FinancialOperationHasher;

namespace Sankrav.Retail.Application.Features.SupplierReturns.Services;

internal static class SupplierReturnCreditIntentHash
{
    public static string Compute(Guid id, SupplierReturnCreditRequest canonical, IReadOnlyList<SupplierReturnCreditNoteInput> notes)
    {
        // Preserve the original payload of receipts created before supplier credit notes were supported.
        var request = new
        {
            canonical.OperationKey,
            canonical.ExpectedVersion,
            canonical.Reason,
            canonical.SupplierReference,
            canonical.Lines
        };
        return notes.Count == 0
            ? FinancialOperationHasher.Compute(new { id, request })
            : FinancialOperationHasher.Compute(new
            {
                id,
                request,
                creditNotes = notes.OrderBy(note => note.OriginalBillId).Select(Normalize)
            });
    }

    private static SupplierReturnCreditNoteInput Normalize(SupplierReturnCreditNoteInput note) => note with
    {
        SupplierDocumentNumber = note.SupplierDocumentNumber?.Trim()!,
        RoundOff = NormalizeAmount(note.RoundOff),
        Lines = note.Lines.OrderBy(line => line.ReturnLineId).Select(line => line with
        {
            TaxableValue = NormalizeAmount(line.TaxableValue),
            TaxOverride = line.TaxOverride is { } tax ? NormalizeAmount(tax) : null,
            Cess = line.Cess is { } cess ? NormalizeAmount(cess) : null,
        }).ToArray(),
    };
}

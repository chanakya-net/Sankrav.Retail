using System.Globalization;
using Sankrav.Retail.Application.Features.GstReturns.Gstr1.Model;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.GstReturns.Gstr1.Services;

/// <summary>
/// Pure assembler that transforms outward ledger rows and supporting facts into a deterministic
/// <see cref="Gstr1Report"/> for either <see cref="GstReturnType.Gstr1"/> or <see cref="GstReturnType.Iff"/>.
/// </summary>
public static class Gstr1ReportAssembler
{
    public static Gstr1Report Assemble(Gstr1SourceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var isIff = input.Key.ReturnType == GstReturnType.Iff;
        var classified = Gstr1RowClassifier.Classify(input);
        var scopedDocs = isIff
            ? classified.Where(doc => doc.IsRegisteredBuyer).ToArray()
            : classified;

        var b2b = Gstr1B2bSectionBuilder.Build(scopedDocs);
        var cdnr = Gstr1CreditNoteSectionBuilder.BuildCdnr(scopedDocs);
        IReadOnlyList<Gstr1B2clInvoice> b2cl = isIff ? [] : Gstr1B2cSectionBuilder.BuildB2cl(scopedDocs);
        IReadOnlyList<Gstr1B2csRow> b2cs = isIff ? [] : Gstr1B2cSectionBuilder.BuildB2cs(scopedDocs);
        IReadOnlyList<Gstr1CreditNote> cdnur = isIff ? [] : Gstr1CreditNoteSectionBuilder.BuildCdnur(scopedDocs);
        IReadOnlyList<Gstr1NilRow> exemp = isIff ? [] : Gstr1ExemptSectionBuilder.Build(scopedDocs);
        var (hsnB2b, hsnB2c) = isIff
            ? (Array.Empty<Gstr1HsnRow>(), Array.Empty<Gstr1HsnRow>())
            : Gstr1HsnSectionBuilder.Build(scopedDocs);
        var docsResult = isIff
            ? new Gstr1DocumentsBuildResult([], 0, [])
            : Gstr1DocumentsSectionBuilder.Build(scopedDocs, input.ExpiredLeases);

        var checklist = Gstr1ChecklistBuilder.Build(input, scopedDocs, docsResult);
        var documentCount = scopedDocs.Count(doc => !doc.IsCancelled && !doc.AlreadyReportedInIff);
        var totals = Gstr1Totals.FromSections(b2b, b2cl, b2cs, cdnr, cdnur, documentCount);
        var carriedForwardCount = scopedDocs.Count(doc => !doc.IsCancelled && doc.CarriedForwardFrom.HasValue);

        // GST portal fp (MMYYYY) uses the return's end month (the single month for Monthly/IFF,
        // and the third month of the quarter for Quarterly GSTR-1).
        var fp = input.Key.PeriodEnd.ToString("MMyyyy", CultureInfo.InvariantCulture);

        return new Gstr1Report(
            input.Key.ReturnType,
            input.Key.PeriodKind,
            input.Key.PeriodStart,
            input.Key.PeriodEnd,
            fp,
            input.Key.Gstin,
            input.FilingFrequency,
            carriedForwardCount,
            input.ChecklistFacts.UnprojectedSalesCount,
            totals,
            b2b,
            b2cl,
            b2cs,
            cdnr,
            cdnur,
            exemp,
            hsnB2b,
            hsnB2c,
            docsResult.Series,
            checklist);
    }
}

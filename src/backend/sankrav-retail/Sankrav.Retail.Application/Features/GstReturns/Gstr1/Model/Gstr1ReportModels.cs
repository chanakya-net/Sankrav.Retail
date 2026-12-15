using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.GstReturns.Gstr1.Model;

public enum Gstr1ChecklistSeverity
{
    Blocking = 1,
    Warning = 2,
    Info = 3,
}

public static class Gstr1ChecklistCodes
{
    public const string SnapshotlessSales = "SnapshotlessSales";
    public const string UnprojectedSales = "UnprojectedSales";
    public const string MissingHsn = "MissingHsn";
    public const string InvalidBuyerGstin = "InvalidBuyerGstin";
    public const string PeriodNotEnded = "PeriodNotEnded";
    public const string GstinChangedInPeriod = "GstinChangedInPeriod";
    public const string NeedsClassReview = "NeedsClassReview";
    public const string CreditNoteTimeLimit = "CreditNoteTimeLimit";
    public const string NumberingGaps = "NumberingGaps";
    public const string PreviousPeriodNotFiled = "PreviousPeriodNotFiled";
    public const string CarriedForward = "CarriedForward";
    public const string RefusedSupplyTypes = "RefusedSupplyTypes";
}

public sealed record Gstr1RateItem(
    decimal RatePercent,
    decimal TaxableValue,
    decimal Igst,
    decimal Cgst,
    decimal SgstUtgst,
    decimal Cess);

public sealed record Gstr1B2bInvoice(
    string RecipientGstin,
    string? RecipientName,
    string InvoiceNumber,
    DateOnly InvoiceDate,
    decimal InvoiceValue,
    string PlaceOfSupply,
    bool ReverseCharge,
    string InvoiceType,
    DateOnly? CarriedForwardFrom,
    IReadOnlyList<Gstr1RateItem> Items);

public sealed record Gstr1B2clInvoice(
    string InvoiceNumber,
    DateOnly InvoiceDate,
    decimal InvoiceValue,
    string PlaceOfSupply,
    DateOnly? CarriedForwardFrom,
    IReadOnlyList<Gstr1RateItem> Items);

public sealed record Gstr1B2csRow(
    string SupplyType,
    string Type,
    string PlaceOfSupply,
    decimal RatePercent,
    decimal TaxableValue,
    decimal Igst,
    decimal Cgst,
    decimal SgstUtgst,
    decimal Cess);

public sealed record Gstr1CreditNote(
    string? RecipientGstin,
    string? RecipientName,
    string SupplyCategory,
    string NoteNumber,
    DateOnly NoteDate,
    decimal NoteValue,
    string PlaceOfSupply,
    bool ReverseCharge,
    string InvoiceType,
    DateOnly? CarriedForwardFrom,
    IReadOnlyList<Gstr1RateItem> Items);

public sealed record Gstr1NilRow(
    string SupplyType,
    decimal NilRated,
    decimal Exempt,
    decimal NonGst);

public sealed record Gstr1HsnRow(
    string HsnSac,
    string Description,
    string Uqc,
    decimal Quantity,
    decimal RatePercent,
    decimal TaxableValue,
    decimal Igst,
    decimal Cgst,
    decimal SgstUtgst,
    decimal Cess);

public sealed record Gstr1DocumentSeries(
    int DocNum,
    string DocumentType,
    string Series,
    string From,
    string To,
    int TotalCount,
    int CancelledCount,
    int NetIssuedCount);

public sealed record Gstr1ChecklistItem(
    string Code,
    Gstr1ChecklistSeverity Severity,
    int Count,
    IReadOnlyList<string> Samples);

public sealed record Gstr1Totals(
    decimal TaxableValue,
    decimal Igst,
    decimal Cgst,
    decimal SgstUtgst,
    decimal Cess,
    int DocumentCount)
{
    /// <summary>
    /// Nets each tax column across the outward sections: invoices and B2CS rows add, credit notes subtract.
    /// The document count is the caller's, because a live report and a filed snapshot count documents differently.
    /// </summary>
    internal static Gstr1Totals FromSections(
        IReadOnlyList<Gstr1B2bInvoice> b2b,
        IReadOnlyList<Gstr1B2clInvoice> b2cl,
        IReadOnlyList<Gstr1B2csRow> b2cs,
        IReadOnlyList<Gstr1CreditNote> cdnr,
        IReadOnlyList<Gstr1CreditNote> cdnur,
        int documentCount)
    {
        var taxable = b2b.Sum(decimal (Gstr1B2bInvoice i) => i.Items.Sum(x => x.TaxableValue))
            + b2cl.Sum(decimal (Gstr1B2clInvoice i) => i.Items.Sum(x => x.TaxableValue))
            + b2cs.Sum(r => r.TaxableValue)
            - cdnr.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.TaxableValue))
            - cdnur.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.TaxableValue));

        var igst = b2b.Sum(decimal (Gstr1B2bInvoice i) => i.Items.Sum(x => x.Igst))
            + b2cl.Sum(decimal (Gstr1B2clInvoice i) => i.Items.Sum(x => x.Igst))
            + b2cs.Sum(r => r.Igst)
            - cdnr.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.Igst))
            - cdnur.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.Igst));

        var cgst = b2b.Sum(decimal (Gstr1B2bInvoice i) => i.Items.Sum(x => x.Cgst))
            + b2cs.Sum(r => r.Cgst)
            - cdnr.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.Cgst))
            - cdnur.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.Cgst));

        var sgst = b2b.Sum(decimal (Gstr1B2bInvoice i) => i.Items.Sum(x => x.SgstUtgst))
            + b2cs.Sum(r => r.SgstUtgst)
            - cdnr.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.SgstUtgst))
            - cdnur.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.SgstUtgst));

        var cess = b2b.Sum(decimal (Gstr1B2bInvoice i) => i.Items.Sum(x => x.Cess))
            + b2cl.Sum(decimal (Gstr1B2clInvoice i) => i.Items.Sum(x => x.Cess))
            + b2cs.Sum(r => r.Cess)
            - cdnr.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.Cess))
            - cdnur.Sum(decimal (Gstr1CreditNote n) => n.Items.Sum(x => x.Cess));

        return new Gstr1Totals(taxable, igst, cgst, sgst, cess, documentCount);
    }
}

public sealed record Gstr1Report(
    GstReturnType ReturnType,
    GstPeriodKind PeriodKind,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Fp,
    string Gstin,
    GstFilingFrequency FilingFrequency,
    int CarriedForwardCount,
    int UnprojectedSalesCount,
    Gstr1Totals Totals,
    IReadOnlyList<Gstr1B2bInvoice> B2b,
    IReadOnlyList<Gstr1B2clInvoice> B2cl,
    IReadOnlyList<Gstr1B2csRow> B2cs,
    IReadOnlyList<Gstr1CreditNote> Cdnr,
    IReadOnlyList<Gstr1CreditNote> Cdnur,
    IReadOnlyList<Gstr1NilRow> Exemp,
    IReadOnlyList<Gstr1HsnRow> HsnB2b,
    IReadOnlyList<Gstr1HsnRow> HsnB2c,
    IReadOnlyList<Gstr1DocumentSeries> Docs,
    IReadOnlyList<Gstr1ChecklistItem> Checklist);

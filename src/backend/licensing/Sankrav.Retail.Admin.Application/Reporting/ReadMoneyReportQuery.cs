using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Reporting;

/// <summary>A provider's page of the verified money report; the filters are still unparsed text.</summary>
public sealed record ReadMoneyReportQuery(AdminSessionCaller Caller, MoneyReportRequest Request)
{
    /// <summary>The caller's session is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadMoneyReportQuery);
}

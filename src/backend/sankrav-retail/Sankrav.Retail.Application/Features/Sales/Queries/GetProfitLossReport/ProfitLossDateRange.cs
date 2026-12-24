namespace Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;

/// <summary>
/// The period of a profit and loss report, shared by the on-screen report, the direct export and the
/// export job. Building the report reads every sale line in the period, so its length is limited.
/// </summary>
public static class ProfitLossDateRange
{
    private const int MaxDays = 90;
    private const int DefaultDays = 7;

    public static bool IsOrdered(DateOnly from, DateOnly to) => from <= to;

    /// <summary>Counts both end dates, as the dashboard does.</summary>
    public static bool IsTooLong(DateOnly from, DateOnly to) => to.DayNumber - from.DayNumber >= MaxDays;

    /// <summary>
    /// Fills in missing dates. Without a start the period is the last seven days; without an end it runs to
    /// today, or to the longest allowed period when the start is further back than that.
    /// </summary>
    public static (DateOnly From, DateOnly To) Resolve(DateOnly? from, DateOnly? to, DateOnly today)
    {
        if (from is not { } start)
        {
            var end = to ?? today;
            return (end.AddDays(1 - DefaultDays), end);
        }

        return (start, to ?? (IsTooLong(start, today) ? start.AddDays(MaxDays - 1) : today));
    }
}

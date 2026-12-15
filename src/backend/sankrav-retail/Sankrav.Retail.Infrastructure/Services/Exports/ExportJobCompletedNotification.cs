using Sankrav.Retail.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Sankrav.Retail.Infrastructure.Services.Exports;

/// <summary>
/// Pushes the ExportJobCompleted shop update after a job reaches a terminal state. Delivery is best effort:
/// a failure is logged through the caller's logger and never fails the job.
/// </summary>
internal static partial class ExportJobCompletedNotification
{
    public static async Task SendBestEffortAsync(
        IShopUpdatesNotifier notifier,
        ILogger logger,
        Guid shopId,
        Guid jobId,
        DateTimeOffset occurredOn,
        CancellationToken cancellationToken)
    {
        try
        {
            await notifier.NotifyShopUpdateAsync(
                "ExportJobCompleted",
                shopId,
                [jobId],
                occurredOn,
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogNotificationFailure(logger, jobId, shopId, ex.GetType().Name);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to push ExportJobCompleted signal for job {JobId} in shop {ShopId} ({Cause}).")]
    private static partial void LogNotificationFailure(ILogger logger, Guid jobId, Guid shopId, string cause);
}

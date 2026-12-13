using System.Threading.Channels;
using Sankrav.Retail.Application.Features.Exports.Jobs;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Sankrav.Retail.Infrastructure.Services.Exports;

internal sealed class ExportJobWakeupQueue : IExportJobWakeupSignal
{
    private const int ChannelCapacity = 1024;

    private readonly Channel<(Guid ShopId, Guid JobId)> _channel = Channel.CreateBounded<(Guid, Guid)>(
        new BoundedChannelOptions(ChannelCapacity)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = false,
            SingleWriter = false,
        });

    public ChannelReader<(Guid ShopId, Guid JobId)> Reader => _channel.Reader;

    public ValueTask NotifyQueuedAsync(
        Guid shopId,
        Guid jobId,
        CancellationToken cancellationToken = default)
    {
        _channel.Writer.TryWrite((shopId, jobId));
        return ValueTask.CompletedTask;
    }
}

internal sealed class ExportJobLimitPolicy(IOptions<ExportJobOptions> options) : IExportJobLimitPolicy
{
    public int MaxActiveJobsPerShop => options.Value.MaxActiveJobsPerShop;
}

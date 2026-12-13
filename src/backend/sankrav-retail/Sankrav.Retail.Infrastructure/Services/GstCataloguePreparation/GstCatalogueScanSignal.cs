using System.Threading.Channels;
using Sankrav.Retail.Application.Common.Interfaces;

namespace Sankrav.Retail.Infrastructure.Services.GstCataloguePreparation;

internal sealed class GstCatalogueScanSignal : IGstCatalogueScanSignal
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Signal() => _channel.Writer.TryWrite(true);

    public async ValueTask WaitAsync(CancellationToken cancellationToken) =>
        await _channel.Reader.ReadAsync(cancellationToken);
}

namespace Sankrav.Retail.Application.Common.Interfaces;

public interface IGstCatalogueScanSignal
{
    void Signal();
    ValueTask WaitAsync(CancellationToken cancellationToken);
}

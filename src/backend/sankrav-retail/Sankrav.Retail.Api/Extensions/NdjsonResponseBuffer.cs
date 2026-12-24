using System.Buffers;
using System.Text;

namespace Sankrav.Retail.Api.Extensions;

/// <summary>Sends the first record promptly, then batches that each cost one protected handoff.</summary>
internal sealed class NdjsonResponseBuffer(HttpResponse response)
{
    // Half of Kestrel's 64 KB response buffer. Larger batches would need a faster client to drain them
    // within one handoff's delivery budget, and would leave more data in flight behind a single check.
    internal const int MaxBatchBytes = 32 * 1024;
    private readonly ArrayBufferWriter<byte> _lines = new();

    public bool HasFlushed { get; private set; }

    public async Task WriteAsync(string record, CancellationToken ct)
    {
        var length = Encoding.UTF8.GetByteCount(record) + 1;
        if (_lines.WrittenCount + length > MaxBatchBytes)
        {
            await FlushAsync(ct);
        }

        Encoding.UTF8.GetBytes(record, _lines);
        _lines.Write("\n"u8);
        if (!HasFlushed)
        {
            await FlushAsync(ct);
        }
    }

    public async Task FlushAsync(CancellationToken ct)
    {
        if (_lines.WrittenCount == 0)
        {
            return;
        }

        // The body takes the whole batch in one write. The response's pipe writer would split it into
        // 4 KB segments, each a separate handoff.
        await response.Body.WriteAsync(_lines.WrittenMemory, ct);
        HasFlushed = true;
        _lines.ResetWrittenCount();
    }
}

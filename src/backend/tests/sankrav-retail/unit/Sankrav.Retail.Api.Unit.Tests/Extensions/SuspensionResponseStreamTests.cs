using System.Text;
using ErrorOr;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Api.Unit.Tests.Extensions;

public sealed class SuspensionResponseStreamTests : IDisposable
{
    private readonly HandoffLog _handoffs = new();
    private readonly MemoryStream _transport = new();

    public void Dispose() => _transport.Dispose();

    [Fact]
    public async Task LargeCatalogue_CostsOneAuthorityCheckPerFullBatch()
    {
        var response = CreateSut();
        var records = Enumerable.Range(0, 5_000)
            .Select(index => $$"""{"itemId":"{{Guid.NewGuid():D}}","name":"दूध item {{index:0000}}","barcode":"IB-{{index:000000}}"}""")
            .ToArray();

        await WriteAllAsync(response, records);

        Assert.Equal(records, Encoding.UTF8.GetString(_transport.ToArray()).TrimEnd('\n').Split('\n'));
        Assert.All(_handoffs.Sizes, size => Assert.InRange(size, 1, NdjsonResponseBuffer.MaxBatchBytes));
        var smallestPossible = (int)Math.Ceiling(_transport.Length / (double)NdjsonResponseBuffer.MaxBatchBytes);
        Assert.InRange(_handoffs.Sizes.Count, smallestPossible, smallestPossible + 2);
    }

    [Fact]
    public async Task FirstRecord_IsHandedOffBeforeTheSecondIsProduced()
    {
        var buffer = new NdjsonResponseBuffer(CreateSut());

        await buffer.WriteAsync("first", CancellationToken.None);

        Assert.True(buffer.HasFlushed);
        Assert.Equal("first\n", Encoding.UTF8.GetString(_transport.ToArray()));
    }

    [Fact]
    public async Task Flush_IsCheckedUnlessItFollowsACheckedWrite()
    {
        var body = CreateSut().Body;

        await body.FlushAsync(CancellationToken.None);
        Assert.Single(_handoffs.Sizes);

        await body.WriteAsync("row"u8.ToArray(), CancellationToken.None);
        await body.FlushAsync(CancellationToken.None);
        Assert.Equal(2, _handoffs.Sizes.Count);

        await body.FlushAsync(CancellationToken.None);
        Assert.Equal(3, _handoffs.Sizes.Count);
    }

    [Fact]
    public async Task Revocation_WithholdsEveryBatchAfterTheLastCheckedOne()
    {
        var response = CreateSut();
        _handoffs.AllowedHandoffs = 3;

        await Assert.ThrowsAsync<SuspensionResponseStoppedException>(() =>
            WriteAllAsync(response, Enumerable.Repeat(new string('x', 999), 500)));

        Assert.Equal(3, _handoffs.Sizes.Count);
        Assert.Equal(_handoffs.Sizes.Sum(), _transport.Length);
        await Assert.ThrowsAsync<SuspensionResponseStoppedException>(() => response.Body.FlushAsync(CancellationToken.None));
        Assert.Equal(_handoffs.Sizes.Sum(), _transport.Length);
    }

    private HttpResponse CreateSut()
    {
        var http = new DefaultHttpContext();
        http.Features.Set<IHttpResponseFeature>(new StartedResponse());
        http.Response.ContentType = "application/x-ndjson; charset=utf-8";
        _handoffs.Transport = _transport;
        var shop = Guid.NewGuid();
        var session = new SessionClaims(Guid.NewGuid(), Guid.NewGuid(), 1, 1, shop, "Owner");
        http.Features.Set<IHttpResponseBodyFeature>(
            new SuspensionResponseBodyFeature(http, new StreamResponseBodyFeature(_transport), _handoffs, session, shop));
        return http.Response;
    }

    private static async Task WriteAllAsync(HttpResponse response, IEnumerable<string> records)
    {
        var buffer = new NdjsonResponseBuffer(response);
        foreach (var record in records)
        {
            await buffer.WriteAsync(record, CancellationToken.None);
        }

        await buffer.FlushAsync(CancellationToken.None);
    }

    private sealed class StartedResponse : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }

    private sealed class HandoffLog : ISuspensionAccessReader
    {
        public MemoryStream Transport { get; set; } = new();
        public List<long> Sizes { get; } = [];
        public int AllowedHandoffs { get; set; } = int.MaxValue;

#pragma warning disable IB1004 // The interface fixes this argument order.
        public async Task<Error?> DeliverAsync(Guid shopId, SessionClaims? session, Func<CancellationToken, Task> deliver,
            CancellationToken ct, LicenceAction action = LicenceAction.History, Func<CancellationToken, Task>? prepare = null,
            OwnerResponseAuthority? owner = null)
#pragma warning restore IB1004
        {
            if (Sizes.Count == AllowedHandoffs)
            {
                return Error.Forbidden("Licence.SecuritySuspended");
            }

            var before = Transport.Length;
            await deliver(ct);
            Sizes.Add(Transport.Length - before);
            return null;
        }

        public Task<Error?> ReadActiveShopDenialAsync(Guid shopId, LicenceAction action, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Error?> ReadDenialAsync(SessionClaims session, Guid shopId, LicenceAction action, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}

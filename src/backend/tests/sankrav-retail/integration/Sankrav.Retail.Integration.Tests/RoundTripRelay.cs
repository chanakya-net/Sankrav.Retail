using System.Net;
using System.Net.Sockets;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// Forwards connections to PostgreSQL and counts round trips on the wire. A round trip starts when the client
/// sends after the server last spoke, so statements sent together count once, whatever library sent them.
/// </summary>
internal sealed class RoundTripRelay : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly string _host;
    private readonly int _port;
    private readonly Task _accepting;
    private int _roundTrips;

    public RoundTripRelay(string host, int port)
    {
        _host = host;
        _port = port;
        _listener.Start();
        _accepting = AcceptAsync();
    }

    public (string Host, int Port) Endpoint => ("127.0.0.1", ((IPEndPoint)_listener.LocalEndpoint).Port);

    public int TakeRoundTrips() => Interlocked.Exchange(ref _roundTrips, 0);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _accepting;
        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        List<Task> relays = [];
        try
        {
            while (true)
            {
                relays.Add(RelayAsync(await _listener.AcceptTcpClientAsync(_stop.Token)));
            }
        }
        catch (Exception error) when (error is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            await Task.WhenAll(relays);
        }
    }

    private async Task RelayAsync(TcpClient client)
    {
        using var accepted = client;
        using var server = new TcpClient { NoDelay = true };
        accepted.NoDelay = true;
        var clientSpokeLast = 0;
        try
        {
            await server.ConnectAsync(_host, _port, _stop.Token);
            await Task.WhenAny(
                PumpAsync(accepted, server, () =>
                {
                    if (Interlocked.Exchange(ref clientSpokeLast, 1) == 0)
                    {
                        Interlocked.Increment(ref _roundTrips);
                    }
                }),
                PumpAsync(server, accepted, () => Interlocked.Exchange(ref clientSpokeLast, 0)));
        }
        catch (Exception error) when (error is OperationCanceledException or SocketException)
        {
            // The host closed the connection or the test ended.
        }
    }

    private async Task PumpAsync(TcpClient from, TcpClient to, Action onData)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            int read;
            while ((read = await from.GetStream().ReadAsync(buffer, _stop.Token)) > 0)
            {
                onData();
                await to.GetStream().WriteAsync(buffer.AsMemory(0, read), _stop.Token);
            }
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // Either side closed the connection or the test ended.
        }
    }
}

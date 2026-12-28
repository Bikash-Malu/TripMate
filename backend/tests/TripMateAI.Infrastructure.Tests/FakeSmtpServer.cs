using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TripMateAI.Infrastructure.Tests;

/// <summary>A tiny in-process SMTP server (no TLS, no login) that records what it receives, so the real SMTP path can be tested.</summary>
public sealed class FakeSmtpServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;

    /// <summary>When set, the server answers RCPT TO with this code instead of 250 (e.g. "550 no such user").</summary>
    public string? RejectRecipientWith { get; init; }
    public List<string> Messages { get; } = [];
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public FakeSmtpServer()
    {
        _listener.Start();
        _loop = Task.Run(AcceptAsync);
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                await ServeAsync(client);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException) { }
    }

    private async Task ServeAsync(TcpClient client)
    {
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        async Task Say(string line) => await stream.WriteAsync(Encoding.ASCII.GetBytes(line + "\r\n"), _stop.Token);

        await Say("220 fake ready");
        var data = new StringBuilder();
        var inData = false;
        while (await reader.ReadLineAsync(_stop.Token) is { } line)
        {
            if (inData)
            {
                if (line == ".") { inData = false; Messages.Add(data.ToString()); data.Clear(); await Say("250 queued"); }
                else data.AppendLine(line);
                continue;
            }
            var verb = line.Split(' ')[0].ToUpperInvariant();
            switch (verb)
            {
                case "EHLO" or "HELO": await Say("250 fake"); break;
                case "RCPT": await Say(RejectRecipientWith ?? "250 ok"); break;
                case "DATA": inData = true; await Say("354 go"); break;
                case "QUIT": await Say("221 bye"); return;
                default: await Say("250 ok"); break;
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        try { _loop.Wait(TimeSpan.FromSeconds(2)); } catch (AggregateException) { }
        _stop.Dispose();
    }
}

using System.Net;
using System.Text;

namespace TripMateAI.Infrastructure.Tests;

/// <summary>Scripted HTTP handler: returns queued responses in order and records every request.</summary>
public sealed class FakeHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _responses = new();
    public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

    public FakeHandler Enqueue(HttpStatusCode status, string body)
    {
        _responses.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        return this;
    }

    public FakeHandler EnqueueThrow(Exception ex)
    {
        _responses.Enqueue(() => throw ex);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Calls.Add((request, request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct)));
        return _responses.Count > 0 ? _responses.Dequeue()() : new HttpResponseMessage(HttpStatusCode.InternalServerError);
    }
}

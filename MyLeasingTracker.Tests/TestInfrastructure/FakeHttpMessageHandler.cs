
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MyLeasingTracker.Tests.TestInfrastructure;

internal sealed class FakeHttpMessageHandler
    : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> _responses = new();

    public List<CapturedRequest> Requests { get; } = new();

    public int RequestCount => Requests.Count;

    public void EnqueueResponse(
        HttpStatusCode statusCode,
        string json = "{}")
    {
        _responses.Enqueue(new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json")
        });
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body = request.Content is null
            ? null
            : await request.Content.ReadAsStringAsync(
                cancellationToken);

        Requests.Add(new CapturedRequest(
            request.Method,
            request.RequestUri?.ToString() ?? string.Empty,
            request.Headers.Authorization?.Scheme,
            request.Headers.Authorization?.Parameter,
            body));

        if (_responses.Count == 0)
        {
            throw new InvalidOperationException(
                "Keine weitere HTTP-Testantwort vorbereitet.");
        }

        return _responses.Dequeue();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            while (_responses.TryDequeue(out var response))
            {
                response.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}

internal sealed record CapturedRequest(
    HttpMethod Method,
    string Url,
    string? AuthorizationScheme,
    string? AuthorizationToken,
    string? Body);

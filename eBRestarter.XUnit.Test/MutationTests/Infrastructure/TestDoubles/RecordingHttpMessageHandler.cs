using System.Net;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.TestDoubles;

/// <summary>
/// Answers every request in-process and remembers it, so no request ever reaches the network.
/// </summary>
internal sealed class RecordingHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    private readonly List<HttpRequestMessage> _requests = [];
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond = respond;

    public IReadOnlyList<HttpRequestMessage> Requests => _requests;

    public static RecordingHttpMessageHandler Returning(HttpStatusCode statusCode, string body) =>
        new(_ => new HttpResponseMessage(statusCode) { Content = new StringContent(body) });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _requests.Add(request);

        return Task.FromResult(_respond(request));
    }
}

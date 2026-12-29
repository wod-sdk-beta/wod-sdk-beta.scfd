using System.Net;
using System.Text;

namespace Scfd.Tests.Unit.Client;

/// <summary>Answers every request with one status and JSON body, and keeps what was asked.</summary>
internal sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
{
    public List<string> Paths { get; } = [];

    public HttpRequestMessage? LastRequest { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        Paths.Add(request.RequestUri!.PathAndQuery);
        // Writes the body as a server's read would, so a request that cannot be serialized still fails.
        if (request.Content is not null)
            await request.Content.LoadIntoBufferAsync(cancellationToken);

        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}

using System.Text;

namespace DiplomaFit.Tests;

internal sealed class StubHandler(string path, string json) : HttpMessageHandler
{
    public int Calls { get; private set; }

    public HttpClient CreateClient() => new(this) { BaseAddress = new Uri("https://example.test") };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Calls++;
        Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(request.RequestUri!.AbsolutePath, Is.EqualTo(path));
        return Task.FromResult(new HttpResponseMessage
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
    }
}

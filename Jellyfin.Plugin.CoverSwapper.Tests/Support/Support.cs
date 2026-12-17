using System.Net;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Tests.Support;

public sealed class FakeHttp : HttpMessageHandler
{
    public List<(Uri Uri, string Body, HttpRequestMessage Request)> Calls { get; } = new();

    public Func<Uri, string, (HttpStatusCode Status, string Body)> Respond { get; set; } = (_, _) => (HttpStatusCode.OK, "{}");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
        Calls.Add((request.RequestUri!, body, request));
        var (status, text) = Respond(request.RequestUri!, body);
        return new HttpResponseMessage(status) { Content = new StringContent(text) };
    }

    public HttpClient Client() => new(this);

    public int CallsTo(string hostFragment) => Calls.Count(c => c.Uri.Host.Contains(hostFragment, StringComparison.Ordinal));
}

public sealed class ListLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message)> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Entries.Add((logLevel, formatter(state, exception)));

    public int Warnings => Entries.Count(e => e.Level == LogLevel.Warning);
}

public abstract class TempDirTests : IDisposable
{
    protected string Dir { get; } = Path.Combine(Path.GetTempPath(), "cs-" + Guid.NewGuid().ToString("N"));

    protected TempDirTests() => Directory.CreateDirectory(Dir);

    public void Dispose() => Directory.Delete(Dir, true);
}

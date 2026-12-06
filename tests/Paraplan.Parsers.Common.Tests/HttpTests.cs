using System.Net;
using Polly.Timeout;

namespace Paraplan.Parsers.Common.Tests;

public class HttpTests
{
    private static readonly Uri Page = new("https://www.vsu.by/studentam/raspisanie-zanyatij.html");

    [Fact]
    public async Task Retries_server_errors()
    {
        var server = new FlakyServer(HttpStatusCode.BadGateway, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        var retries = new List<string>();
        using var http = Http.Create(retries.Add, server, TimeSpan.FromMilliseconds(1));

        var response = await http.GetAsync(Page, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, server.Requests);
        Assert.Equal(2, retries.Count);
        Assert.Contains("HTTP 502, retry 1 of 3", retries[0]);
        Assert.StartsWith(Page.ToString(), retries[0]);
    }

    [Fact]
    public async Task Leaves_the_query_out_of_retry_messages()
    {
        // A query can carry an API key, and retry messages go to logs.
        var server = new FlakyServer(HttpStatusCode.BadGateway, HttpStatusCode.OK);
        var retries = new List<string>();
        using var http = Http.Create(retries.Add, server, TimeSpan.FromMilliseconds(1));

        await http.GetAsync("https://example.com/export.php?date=2026-12-07&apikey=secret", TestContext.Current.CancellationToken);

        var retry = Assert.Single(retries);
        Assert.StartsWith("https://example.com/export.php: HTTP 502", retry);
        Assert.DoesNotContain("secret", retry);
    }

    [Fact]
    public async Task Retries_network_errors()
    {
        var server = new FlakyServer(new HttpRequestException("Connection reset by peer"), HttpStatusCode.OK);
        using var http = Http.Create(transport: server, retryDelay: TimeSpan.FromMilliseconds(1));

        var response = await http.GetAsync(Page, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, server.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.NotModified)]
    public async Task Does_not_retry_deliberate_answers(HttpStatusCode status)
    {
        var server = new FlakyServer(status, HttpStatusCode.OK);
        using var http = Http.Create(transport: server, retryDelay: TimeSpan.FromMilliseconds(1));

        var response = await http.GetAsync(Page, TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(1, server.Requests);
    }

    [Fact]
    public async Task Gives_up_after_three_retries()
    {
        var server = new FlakyServer(Enumerable.Repeat<object>(HttpStatusCode.InternalServerError, 10).ToArray());
        using var http = Http.Create(transport: server, retryDelay: TimeSpan.FromMilliseconds(1));

        var response = await http.GetAsync(Page, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(4, server.Requests); // The first attempt and three retries.
    }

    [Fact]
    public void Failed_requests_are_the_source_s_failures()
    {
        Assert.True(Http.IsRequestFailure(new HttpRequestException("HTTP 502"), CancellationToken.None));
        Assert.True(Http.IsRequestFailure(new TimeoutRejectedException(), CancellationToken.None));
        Assert.True(Http.IsRequestFailure(new TaskCanceledException("timed out"), CancellationToken.None));
        Assert.False(Http.IsRequestFailure(new InvalidOperationException(), CancellationToken.None));
    }

    [Fact]
    public void Ctrl_C_is_not_a_failed_request()
    {
        using var stopped = new CancellationTokenSource();
        stopped.Cancel();

        Assert.False(Http.IsRequestFailure(new OperationCanceledException(stopped.Token), stopped.Token));
    }

    [Fact]
    public async Task A_request_out_of_time_is_a_failed_request()
    {
        var run = TestContext.Current.CancellationToken;

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Http.WithinTimeAsync(token => Task.Delay(Timeout.Infinite, token).ContinueWith(_ => 0, token), run, TimeSpan.FromMilliseconds(10)));

        Assert.True(Http.IsRequestFailure(exception, run));
    }

    [Fact]
    public async Task A_request_in_time_returns_its_result()
    {
        var result = await Http.WithinTimeAsync(_ => Task.FromResult(42), TestContext.Current.CancellationToken);

        Assert.Equal(42, result);
    }

    [Fact]
    public void Identifies_itself()
    {
        using var http = Http.Create();

        Assert.StartsWith("ParaplanParser/", http.DefaultRequestHeaders.UserAgent.ToString());
    }

    /// <summary>Answers with the given status codes or throws the given exceptions, one per request, in order.</summary>
    private sealed class FlakyServer(params object[] answers) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var answer = answers[Math.Min(Requests, answers.Length - 1)];
            Requests++;

            return answer switch
            {
                HttpStatusCode status => Task.FromResult(new HttpResponseMessage(status)),
                Exception exception => Task.FromException<HttpResponseMessage>(exception),
                _ => throw new InvalidOperationException($"Unexpected answer {answer}."),
            };
        }
    }
}

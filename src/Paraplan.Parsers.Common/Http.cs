using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Retry;
using Polly.Timeout;

namespace Paraplan.Parsers.Common;

/// <summary>The HTTP client for institution sites: retries transient failures so a single hiccup does not fail a run.</summary>
/// <remarks>
/// Retried: HTTP 5xx, 408 and 429 (honoring <c>Retry-After</c>), network errors and attempts that time out.
/// Not retried: anything the server answers on purpose, such as 404 or 304.
/// </remarks>
public static class Http
{
    private const int MaxRetries = 3;
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Retries plus their delays (~2, 4, 8 s) fit in this, so the client does not cut them short.</summary>
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The client's own timeout stops at response headers; this one also covers reading the body, retries included.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(3);

    /// <param name="onRetry">Told about every retry, to show it in the output.</param>
    /// <param name="transport">The handler that actually sends requests; replaced in tests.</param>
    /// <param name="retryDelay">The delay before the first retry; shortened in tests.</param>
    /// <param name="version">The parser's version, for the User-Agent the sites see.</param>
    public static HttpClient Create(
        Action<string>? onRetry = null,
        HttpMessageHandler? transport = null,
        TimeSpan? retryDelay = null,
        string version = "0.0.0")
    {
        var pipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = MaxRetries,
                Delay = retryDelay ?? FirstRetryDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = args =>
                {
                    onRetry?.Invoke(Describe(args));
                    return ValueTask.CompletedTask;
                },
            })
            .AddTimeout(AttemptTimeout)
            .Build();

        var handler = new ResilienceHandler(pipeline)
        {
            InnerHandler = transport ?? new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) },
        };

        var client = new HttpClient(handler) { Timeout = TotalTimeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"ParaplanParser/{version} (+https://github.com/paraplan/parsers)");
        return client;
    }

    /// <summary>
    /// Runs <paramref name="request"/>, body included, and cancels it if it takes longer than a request may.
    /// Running out of time throws an <see cref="OperationCanceledException"/> that <see cref="IsRequestFailure"/> counts.
    /// </summary>
    /// <param name="cancellationToken">The run's own token: Ctrl+C.</param>
    /// <param name="timeout">How long the request may take; shortened in tests.</param>
    public static async Task<T> WithinTimeAsync<T>(
        Func<CancellationToken, Task<T>> request, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(timeout ?? RequestTimeout);
        return await request(limited.Token);
    }

    /// <summary>
    /// Whether <paramref name="exception"/> is a request that failed, after its retries: the server answered with an
    /// error, the network failed, or the request ran out of time. Such a failure is the source's, and the run goes on
    /// without that response. Not when <paramref name="cancellationToken"/>, the run's own, was cancelled: that is
    /// Ctrl+C, and it stops the run.
    /// </summary>
    public static bool IsRequestFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or TimeoutRejectedException ||
        (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    /// <summary>«https://…/raspisanie.html: HTTP 502, retry 1 of 3 in 2.1 s».</summary>
    /// <remarks>The URL without its query: a query can carry an API key, and the message goes to logs.</remarks>
    private static string Describe(OnRetryArguments<HttpResponseMessage> args)
    {
        var url = args.Context.GetRequestMessage()?.RequestUri?.GetLeftPart(UriPartial.Path) ?? "request";
        var reason = args.Outcome.Exception?.Message ?? $"HTTP {(int)args.Outcome.Result!.StatusCode}";
        return $"{url}: {reason}, retry {args.AttemptNumber + 1} of {MaxRetries} in {args.RetryDelay.TotalSeconds:0.0} s";
    }
}

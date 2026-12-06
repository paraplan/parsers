using System.Net;
using System.Text;
using Paraplan.Parsers.Vsce.Fetching;

namespace Paraplan.Parsers.Vsce.Tests.Fetching;

public sealed class SourceTests : IDisposable
{
    private const string NoSchedule = """{"code":0,"message":"Расписание не найдено"}""";
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private readonly string _dir = Directory.CreateTempSubdirectory("vsce-tests-").FullName;
    private readonly FakeServer _server = new();

    [Fact]
    public async Task Asks_for_the_day_with_the_key()
    {
        _server.Answer(HttpStatusCode.OK, Day("2026-12-07"));

        await NewSource().FetchAsync(Monday, TestContext.Current.CancellationToken);

        var query = _server.LastRequest!.Query;
        Assert.Contains("actdate=now", query);
        Assert.Contains("date=2026-12-07", query);
        Assert.Contains("apikey=secret", query);
    }

    [Fact]
    public async Task Keeps_a_day_with_a_schedule()
    {
        _server.Answer(HttpStatusCode.OK, Day("2026-12-07"));

        var result = await NewSource().FetchAsync(Monday, TestContext.Current.CancellationToken);

        Assert.True(result.Published);
        Assert.Equal(FetchStatus.New, result.Status);
        Assert.Equal(Day("2026-12-07"), await File.ReadAllTextAsync(result.Path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Keeps_a_day_without_a_schedule_as_an_answer()
    {
        // HTTP 400 with code 0: the day is not published, a Sunday, a holiday.
        _server.Answer(HttpStatusCode.BadRequest, NoSchedule);
        var source = NewSource();
        await source.FetchAsync(Monday, TestContext.Current.CancellationToken);

        var result = await source.FetchAsync(Monday, TestContext.Current.CancellationToken);

        Assert.False(result.Published);
        Assert.Equal(FetchStatus.Unchanged, result.Status);
    }

    [Fact]
    public async Task A_refused_key_is_a_refusal_for_every_day()
    {
        _server.Answer(HttpStatusCode.BadRequest, """{"code":-6,"message":"Пользователь с данным ключом API не найден"}""");

        var error = await Assert.ThrowsAsync<RefusedException>(() => NewSource().FetchAsync(Monday, TestContext.Current.CancellationToken));

        Assert.Contains("code -6", error.Message);
        Assert.Contains("VSCE_API_KEY", error.Message);
        Assert.DoesNotContain("secret", error.Message);
    }

    [Fact]
    public async Task A_server_error_says_what_the_server_said()
    {
        _server.Answer(HttpStatusCode.InternalServerError, """{"code":0,"message":"Argument #1 ($id) must be of type string"}""");

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => NewSource().FetchAsync(Monday, TestContext.Current.CancellationToken));

        Assert.IsNotType<RefusedException>(error);
        Assert.StartsWith("HTTP 500: «Argument #1", error.Message);
    }

    [Fact]
    public async Task An_answer_that_is_not_json_is_invalid_data()
    {
        _server.Answer(HttpStatusCode.OK, "<html>Maintenance</html>");

        await Assert.ThrowsAsync<InvalidDataException>(() => NewSource().FetchAsync(Monday, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_refused_certificate_is_a_refusal_for_every_day()
    {
        // The pin refused the server's certificate, and the handshake failed.
        var pin = new CertificatePin("pinned=");
        using var certificate = SelfSigned();
        pin.Accepts(certificate, System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors);
        _server.Fail(new HttpRequestException("The SSL connection could not be established"));

        var error = await Assert.ThrowsAsync<RefusedException>(() => NewSource(pin).FetchAsync(Monday, TestContext.Current.CancellationToken));

        Assert.Contains("certificate has changed", error.Message);
        Assert.Contains(CertificatePin.KeyOf(certificate), error.Message);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private Source NewSource(CertificatePin? pin = null)
    {
        var manifest = Manifest.Load(Path.Combine(_dir, "manifest.json"));
        return new Source(new HttpClient(_server), new Archive(_dir), manifest, "secret", pin);
    }

    private static string Day(string date) => $$"""{"date":"{{date}}","bells":{"name":"Основное","hours":[]},"areas":[]}""";

    internal static System.Security.Cryptography.X509Certificates.X509Certificate2 SelfSigned()
    {
        using var key = System.Security.Cryptography.ECDsa.Create();
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest(
            "CN=Schedule Control Software", key, System.Security.Cryptography.HashAlgorithmName.SHA256);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-3), DateTimeOffset.UtcNow.AddYears(-2));
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        private Func<HttpResponseMessage>? _answer;

        public Uri? LastRequest { get; private set; }

        public void Answer(HttpStatusCode status, string body) =>
            _answer = () => new HttpResponseMessage(status)
            {
                // The real server says text/html whatever the body.
                Content = new StringContent(body, Encoding.UTF8, "text/html"),
            };

        public void Fail(Exception exception) => _answer = () => throw exception;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request.RequestUri;
            return Task.FromResult(_answer!());
        }
    }
}

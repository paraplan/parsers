using System.Net;
using System.Text;
using Paraplan.Parsers.Vsu.Discovery;

namespace Paraplan.Parsers.Vsu.Tests.Discovery;

public class CrawlerTests
{
    [Fact]
    public async Task Keeps_a_file_linked_from_two_pages_once()
    {
        // Both faculties link the same schedule, as a joint one could be.
        var site = new FakeSite
        {
            [Site.ScheduleIndex] = """
                <a href="/universitet/fakultety/a/raspisanie.html">Факультет А</a>
                <a href="/universitet/fakultety/b/raspisanie.html">Факультет Б</a>
                """,
            [new Faculty("a", "").SchedulePage] = Article("/images/rasp/joint.xlsx", "/images/rasp/a.xlsx"),
            [new Faculty("b", "").SchedulePage] = Article("/images/rasp/joint.xlsx"),
            [Faculty.Masters.SchedulePage] = Article(),
        };

        var result = await new Crawler(new HttpClient(site)).CrawlAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
        Assert.Equal(new[] { "joint.xlsx", "a.xlsx" }, result.Files.Select(f => Path.GetFileName(f.Url.AbsolutePath)));
        Assert.Equal("a", result.Files[0].Faculty.Slug); // Kept under the first page that links it.
    }

    [Fact]
    public async Task Names_the_page_of_a_layout_error_once()
    {
        // The faculty list has no faculty links: the site's layout has changed.
        var site = new FakeSite
        {
            [Site.ScheduleIndex] = "<p>Nothing here</p>",
            [Faculty.Masters.SchedulePage] = Article(),
        };

        var result = await new Crawler(new HttpClient(site)).CrawlAsync(cancellationToken: TestContext.Current.CancellationToken);

        var error = Assert.Single(result.Errors);
        Assert.Equal(Site.ScheduleIndex, error.Page);
        Assert.Equal("No faculty links found.", error.Message);
    }

    private static string Article(params string[] links) =>
        "<div itemprop=\"articleBody\">" +
        string.Concat(links.Select(link => $"<p><a href=\"{link}\">Расписание занятий</a></p>")) +
        "</div>";

    /// <summary>Serves pages by URL; anything else is 404.</summary>
    private sealed class FakeSite : HttpMessageHandler
    {
        private readonly Dictionary<Uri, string> _pages = [];

        public string this[Uri url] { set => _pages[url] = value; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_pages.TryGetValue(request.RequestUri!, out var html)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, "text/html") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

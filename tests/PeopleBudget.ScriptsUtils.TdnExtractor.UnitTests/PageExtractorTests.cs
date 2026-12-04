using System.Net;
using PeopleBudget.ScriptsUtils.TdnExtractor;

namespace PeopleBudget.ScriptsUtils.TdnExtractor.UnitTests;

public class PageExtractorTests
{
    /// <summary>Handler que responde por rota e registra cada requisicao recebida.</summary>
    private sealed class FakeTdn : HttpMessageHandler
    {
        private readonly Dictionary<string, Queue<(HttpStatusCode Status, string Body)>> _routes = [];

        public List<HttpRequestMessage> Requests { get; } = [];

        public FakeTdn On(string pathAndQueryPrefix, string body, HttpStatusCode status = HttpStatusCode.OK)
        {
            if (!_routes.TryGetValue(pathAndQueryPrefix, out var queue))
            {
                queue = new Queue<(HttpStatusCode, string)>();
                _routes[pathAndQueryPrefix] = queue;
            }

            queue.Enqueue((status, body));
            return this;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            string path = request.RequestUri!.PathAndQuery;
            var route = _routes.Where(entry => path.StartsWith(entry.Key, StringComparison.Ordinal)).OrderByDescending(entry => entry.Key.Length).FirstOrDefault();
            if (route.Value is null || route.Value.Count == 0)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"results":[],"size":0}""") });
            }

            var (status, body) = route.Value.Count > 1 ? route.Value.Dequeue() : route.Value.Peek();
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static string PageJson(string id, string title, string ancestors = "[]")
        => $$$"""{"id":"{{{id}}}","title":"{{{title}}}","type":"page","space":{"key":"PROT"},"ancestors":{{{ancestors}}},"version":{"number":3,"when":"2026-01-02T00:00:00.000Z","by":{"displayName":"Fulano"}},"metadata":{"labels":{"results":[{"name":"folha"}]}},"body":{"storage":{"value":"<p>{{{title}}}</p>"}},"_links":{"webui":"/x"}}""";

    private static (PageExtractor Extractor, List<TimeSpan> Waits) Build(FakeTdn handler)
    {
        List<TimeSpan> waits = [];
        TdnClient client = new(new HttpClient(handler), "JSESSIONID=abc", delay: wait => { waits.Add(wait); return Task.CompletedTask; }, log: TextWriter.Null);
        return (new PageExtractor(client, TextWriter.Null, TextWriter.Null), waits);
    }

    [Fact]
    public async Task PercorreFilhos_E_ColetaAnexos()
    {
        FakeTdn handler = new FakeTdn()
            .On("/rest/api/content/1?", PageJson("1", "Raiz"))
            .On("/rest/api/content/1/child/page", """{"results":[{"id":"2"}],"size":1}""")
            .On("/rest/api/content/1/child/attachment", """{"results":[{"id":"att9","title":"Tela.png","metadata":{"mediaType":"image/png"},"extensions":{"fileSize":123},"_links":{"download":"/download/attachments/1/Tela.png"},"version":{"when":"2026"}}],"size":1}""")
            .On("/rest/api/content/2?", PageJson("2", "Filha", """[{"id":"1","title":"Raiz"}]"""));

        TdnDump dump = await Build(handler).Extractor.ExtractAsync(["1"], maxDepth: 10, includeAttachments: true);

        Assert.Equal(["1", "2"], dump.Pages.Keys.Order());
        TdnPage child = dump.Pages["2"];
        Assert.Equal("1", child.RootId);
        Assert.Equal("PROT", child.SpaceKey);
        Assert.Equal("Fulano", child.Version!.By);
        Assert.Equal(["folha"], child.Labels);
        Assert.Equal("Raiz", Assert.Single(child.Ancestors).Title);
        TdnAttachment attachment = Assert.Single(dump.Attachments);
        Assert.Equal(("1", "image/png", 123L), (attachment.PageId, attachment.MediaType, attachment.FileSize));
        Assert.Equal(2, dump.Stats!.TotalPages);
    }

    [Fact]
    public async Task EnviaCookie_E_UserAgentPadrao()
    {
        FakeTdn handler = new FakeTdn().On("/rest/api/content/1?", PageJson("1", "Raiz"));

        await Build(handler).Extractor.ExtractAsync(["1"], 10, includeAttachments: false);

        HttpRequestMessage first = handler.Requests[0];
        Assert.Equal("JSESSIONID=abc", first.Headers.GetValues("Cookie").Single());
        Assert.Contains("Chrome/131", string.Join(' ', first.Headers.GetValues("User-Agent")));
        Assert.Contains("expand=body.storage%2Cancestors", first.RequestUri!.Query);
    }

    [Fact]
    public async Task RespeitaProfundidadeMaxima()
    {
        FakeTdn handler = new FakeTdn()
            .On("/rest/api/content/1?", PageJson("1", "Raiz"))
            .On("/rest/api/content/1/child/page", """{"results":[{"id":"2"}],"size":1}""")
            .On("/rest/api/content/2?", PageJson("2", "Filha"));

        TdnDump dump = await Build(handler).Extractor.ExtractAsync(["1"], maxDepth: 0, includeAttachments: false);

        Assert.Equal(["1"], dump.Pages.Keys);
    }

    [Fact]
    public async Task RefazEmErro5xx_E_EsperaUmMinutoEm429()
    {
        FakeTdn handler = new FakeTdn()
            .On("/rest/api/content/1?", "{}", HttpStatusCode.BadGateway)
            .On("/rest/api/content/1?", "{}", HttpStatusCode.TooManyRequests)
            .On("/rest/api/content/1?", PageJson("1", "Raiz"));
        var (extractor, waits) = Build(handler);

        TdnDump dump = await extractor.ExtractAsync(["1"], 10, includeAttachments: false);

        Assert.True(dump.Pages.ContainsKey("1"));
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(120)], waits);
    }

    [Fact]
    public async Task PaginaQueFalha_NaoDerrubaAExtracao()
    {
        FakeTdn handler = new FakeTdn()
            .On("/rest/api/content/1?", "{}", HttpStatusCode.Forbidden)
            .On("/rest/api/content/5?", PageJson("5", "Outra"));

        TdnDump dump = await Build(handler).Extractor.ExtractAsync(["1", "5"], 10, includeAttachments: false);

        Assert.Equal(["5"], dump.Pages.Keys);
    }

    [Fact]
    public async Task Paginacao_PedeAProximaPaginaQuandoAAtualVemCheia()
    {
        string full = "{\"results\":[" + string.Join(',', Enumerable.Range(100, 200).Select(id => $"{{\"id\":\"{id}\"}}")) + "],\"size\":200}";
        FakeTdn handler = new FakeTdn()
            .On("/rest/api/content/1?", PageJson("1", "Raiz"))
            .On("/rest/api/content/1/child/page?limit=200&start=0", full)
            .On("/rest/api/content/1/child/page?limit=200&start=200", """{"results":[{"id":"999"}],"size":1}""");

        TdnDump dump = await Build(handler).Extractor.ExtractAsync(["1"], maxDepth: 0, includeAttachments: false);

        Assert.Contains(handler.Requests, request => request.RequestUri!.Query.Contains("start=200"));
        Assert.Single(dump.Pages);
    }

    [Fact]
    public void Dump_IdaEVoltaPreservaOFormatoSnakeCase()
    {
        string path = Path.Combine(Path.GetTempPath(), $"tdn-dump-{Guid.NewGuid():N}.json");
        try
        {
            new TdnDump { RootIds = ["1"], RootId = "1", Pages = { ["1"] = new TdnPage { Id = "1", Title = "Açúcar", BodyStorage = "<p/>" } } }.Save(path);
            string json = File.ReadAllText(path);

            Assert.Contains("\"schema_version\": 2", json);
            Assert.Contains("\"body_storage\"", json);
            Assert.Contains("Açúcar", json);
            Assert.Equal("Açúcar", TdnDump.Load(path).Pages["1"].Title);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

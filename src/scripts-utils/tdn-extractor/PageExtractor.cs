using System.Text.Json.Nodes;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>
/// Etapa 1: percorre a arvore do Confluence a partir de cada raiz e acumula paginas e
/// metadados de anexos no dump.
///
/// <para>Falha em uma pagina nao derruba a extracao: ela e registrada no log e a arvore
/// segue. Uma pagina ja visitada por outra raiz mantem a raiz em que apareceu primeiro.</para>
/// </summary>
internal sealed class PageExtractor
{
    private const int PageSize = 200;
    private const int MaxOffset = 5000;
    private const string PageExpand = "body.storage,ancestors,version,metadata.labels,space";

    private readonly TdnClient _client;
    private readonly TextWriter _output;
    private readonly TextWriter _errors;

    public PageExtractor(TdnClient client, TextWriter? output = null, TextWriter? errors = null)
    {
        _client = client;
        _output = output ?? Console.Out;
        _errors = errors ?? Console.Error;
    }

    /// <summary>Extrai todas as raizes e devolve o dump montado.</summary>
    /// <param name="rootIds">PageIds raiz.</param>
    /// <param name="maxDepth">Profundidade maxima a partir de cada raiz.</param>
    /// <param name="includeAttachments">Falso pula os metadados de anexos.</param>
    /// <param name="cancellationToken">Cancelamento.</param>
    public async Task<TdnDump> ExtractAsync(
        IReadOnlyList<string> rootIds,
        int maxDepth,
        bool includeAttachments,
        CancellationToken cancellationToken = default)
    {
        TdnDump dump = new()
        {
            RootIds = [.. rootIds],
            RootId = rootIds.FirstOrDefault(),
            BaseUrl = _client.BaseUrl,
            ExtractedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
        };

        foreach (string rootId in rootIds)
        {
            _output.WriteLine($"\n--- Processando raiz {rootId} ---");
            await WalkAsync(rootId, rootId, 0, maxDepth, includeAttachments, dump, cancellationToken);
        }

        dump.Stats = new TdnDumpStats
        {
            TotalPages = dump.Pages.Count,
            TotalAttachments = dump.Attachments.Count,
            TotalRoots = rootIds.Count,
        };
        return dump;
    }

    private async Task WalkAsync(
        string pageId,
        string rootId,
        int depth,
        int maxDepth,
        bool includeAttachments,
        TdnDump dump,
        CancellationToken cancellationToken)
    {
        if (depth > maxDepth)
        {
            _errors.WriteLine($"  [skip max-depth] {pageId}");
            return;
        }

        if (dump.Pages.ContainsKey(pageId))
        {
            return;
        }

        JsonNode page;
        try
        {
            page = await _client.GetJsonAsync($"/rest/api/content/{pageId}?expand={Uri.EscapeDataString(PageExpand)}", cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _errors.WriteLine($"  [erro fetch] page {pageId}: {exception.Message}");
            return;
        }

        dump.Pages[pageId] = ToPage(page, rootId);
        string indent = new(' ', depth * 2);
        _output.WriteLine($"{indent}[ok] {pageId} '{Text(page["title"])}'");

        if (includeAttachments)
        {
            try
            {
                List<JsonNode> attachments = await FetchPagedAsync($"/rest/api/content/{pageId}/child/attachment", "&expand=version,metadata", cancellationToken);
                dump.Attachments.AddRange(attachments.Select(attachment => ToAttachment(attachment, pageId)));
                if (attachments.Count > 0)
                {
                    _output.WriteLine($"{indent}  + {attachments.Count} anexo(s)");
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _errors.WriteLine($"{indent}  [erro anexos] {exception.Message}");
            }
        }

        List<JsonNode> children;
        try
        {
            children = await FetchPagedAsync($"/rest/api/content/{pageId}/child/page", string.Empty, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _errors.WriteLine($"{indent}  [erro filhos] {exception.Message}");
            children = [];
        }

        foreach (JsonNode child in children)
        {
            string? childId = Text(child["id"]);
            if (!string.IsNullOrEmpty(childId))
            {
                await WalkAsync(childId, rootId, depth + 1, maxDepth, includeAttachments, dump, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Pagina uma colecao da REST API. Para quando uma pagina volta menor que o limite ou o
    /// deslocamento passa de 5000, que e o teto de seguranca herdado do extract.py.
    /// </summary>
    private async Task<List<JsonNode>> FetchPagedAsync(string path, string extraQuery, CancellationToken cancellationToken)
    {
        List<JsonNode> results = [];
        int start = 0;
        while (true)
        {
            JsonNode data = await _client.GetJsonAsync($"{path}?limit={PageSize}&start={start}{extraQuery}", cancellationToken);
            if (data["results"] is JsonArray items)
            {
                results.AddRange(items.Where(item => item is not null)!);
            }

            int size = data["size"]?.GetValue<int>() ?? 0;
            if (size < PageSize)
            {
                break;
            }

            start += size;
            if (start > MaxOffset)
            {
                break;
            }
        }

        return results;
    }

    private static TdnPage ToPage(JsonNode page, string rootId)
    {
        JsonNode? version = page["version"];
        return new TdnPage
        {
            Id = Text(page["id"]),
            Title = Text(page["title"]),
            Type = Text(page["type"]),
            SpaceKey = Text(page["space"]?["key"]),
            RootId = rootId,
            Ancestors = page["ancestors"] is JsonArray ancestors
                ? [.. ancestors.Select(ancestor => new TdnAncestor { Id = Text(ancestor?["id"]), Title = Text(ancestor?["title"]) })]
                : [],
            Version = new TdnVersion
            {
                Number = version?["number"]?.GetValue<int>(),
                When = Text(version?["when"]),
                By = Text(version?["by"]?["displayName"]),
            },
            Labels = page["metadata"]?["labels"]?["results"] is JsonArray labels
                ? [.. labels.Select(label => Text(label?["name"]))]
                : [],
            BodyStorage = Text(page["body"]?["storage"]?["value"]) ?? string.Empty,
            Links = page["_links"] is JsonNode links ? System.Text.Json.JsonSerializer.SerializeToElement(links) : null,
        };
    }

    private static TdnAttachment ToAttachment(JsonNode attachment, string pageId) => new()
    {
        PageId = pageId,
        Id = Text(attachment["id"]),
        Title = Text(attachment["title"]),
        MediaType = Text(attachment["metadata"]?["mediaType"]),
        FileSize = attachment["extensions"]?["fileSize"]?.GetValue<long>(),
        DownloadPath = Text(attachment["_links"]?["download"]),
        VersionWhen = Text(attachment["version"]?["when"]),
    };

    private static string? Text(JsonNode? node) => node?.GetValueKind() switch
    {
        null => null,
        System.Text.Json.JsonValueKind.String => node.GetValue<string>(),
        System.Text.Json.JsonValueKind.Null => null,
        _ => node.ToJsonString(),
    };
}

using System.Text.RegularExpressions;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>Destino de uma pagina: arquivo .md e categoria funcional.</summary>
/// <param name="RelativePath">Caminho relativo a pasta de saida, com "/".</param>
/// <param name="Category">Primeira pasta abaixo da raiz, ou o slug da raiz.</param>
internal sealed record PageTarget(string RelativePath, string Category);

/// <summary>
/// Etapa 3: grava um .md por pagina, espelhando a hierarquia do TDN, no envelope do
/// template.md da skill.
///
/// <para>Com uma raiz so, a raiz vira <c>00-overview.md</c> na pasta de saida. Com varias,
/// cada raiz ganha uma subpasta com o slug do titulo, e o <c>00-overview.md</c> dela.</para>
/// </summary>
internal sealed partial class MarkdownWriter
{
    private readonly TextWriter _output;
    private readonly TextWriter _errors;

    public MarkdownWriter(TextWriter? output = null, TextWriter? errors = null)
    {
        _output = output ?? Console.Out;
        _errors = errors ?? Console.Error;
    }

    /// <summary>Converte todas as paginas do dump e devolve quantas gravou.</summary>
    /// <param name="dump">Dump da extracao.</param>
    /// <param name="outputRoot">Pasta de saida dos .md.</param>
    /// <param name="template">Conteudo do template.md.</param>
    public int Write(TdnDump dump, string outputRoot, string template)
    {
        outputRoot = Path.GetFullPath(outputRoot);
        Directory.CreateDirectory(outputRoot);

        List<string> rootIds = RootIds(dump);
        Dictionary<string, string> rootTitles = rootIds.ToDictionary(
            id => id,
            id => dump.Pages.TryGetValue(id, out TdnPage? root) && !string.IsNullOrEmpty(root.Title) ? root.Title : $"root-{id}");
        Dictionary<string, Dictionary<string, string>> attachmentFiles = IndexAttachments(dump.Attachments);

        _output.WriteLine($"==> Conversao: {dump.Pages.Count} paginas, {rootIds.Count} raiz(es), modo={(rootIds.Count <= 1 ? "single" : "multi")}");

        int written = 0;
        List<string> failures = [];
        foreach ((string pageId, TdnPage page) in dump.Pages)
        {
            try
            {
                string title = string.IsNullOrEmpty(page.Title) ? $"Page {pageId}" : page.Title;
                PageTarget target = Target(page, RootOf(page, rootIds), rootTitles, rootIds.Count <= 1);
                string filePath = Path.Combine(outputRoot, target.RelativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

                string content = ConvertBody(dump, page, title, attachmentFiles.GetValueOrDefault(pageId) ?? [], ImagePrefix(outputRoot, filePath, title));
                string markdown = FillTemplate(template, new Dictionary<string, string>
                {
                    ["titulo"] = title,
                    ["categoria"] = target.Category,
                    ["pasta_arquivo"] = target.RelativePath,
                    ["url_tdn"] = $"{dump.BaseUrl}/pages/viewpage.action?pageId={pageId}",
                    ["data_iso"] = DatePart(page.Version?.When),
                    ["slug"] = Slug.From(title),
                    ["referencias_extras"] = $"- `{target.RelativePath}` (este arquivo)",
                    ["conteudo"] = content,
                });

                File.WriteAllText(filePath, markdown);
                written++;
                _output.WriteLine($"[ok] {target.RelativePath}");
            }
            catch (Exception exception)
            {
                failures.Add($"{pageId}: {exception.Message}");
                _errors.WriteLine($"[erro] page {pageId}: {exception.Message}");
            }
        }

        _output.WriteLine($"\n==> {written} arquivo(s) escritos em {outputRoot}");
        if (failures.Count > 0)
        {
            _output.WriteLine($"==> {failures.Count} falha(s):");
            failures.ForEach(failure => _output.WriteLine($"  - {failure}"));
        }

        return written;
    }

    /// <summary>
    /// Raiz a que a pagina pertence: a gravada na extracao, senao a propria pagina ou o
    /// primeiro ancestral que seja raiz, senao a primeira raiz.
    /// </summary>
    public static string RootOf(TdnPage page, IReadOnlyList<string> rootIds)
    {
        if (!string.IsNullOrEmpty(page.RootId))
        {
            return page.RootId;
        }

        string pageId = page.Id ?? string.Empty;
        if (rootIds.Contains(pageId))
        {
            return pageId;
        }

        return page.Ancestors.Select(ancestor => ancestor.Id).FirstOrDefault(id => id is not null && rootIds.Contains(id))
               ?? rootIds.FirstOrDefault()
               ?? pageId;
    }

    /// <summary>Caminho do .md e categoria de uma pagina.</summary>
    /// <param name="page">Pagina.</param>
    /// <param name="rootId">Raiz a que ela pertence.</param>
    /// <param name="rootTitles">Titulo de cada raiz.</param>
    /// <param name="singleRoot">Verdadeiro quando o dump tem uma raiz so.</param>
    public static PageTarget Target(TdnPage page, string rootId, IReadOnlyDictionary<string, string> rootTitles, bool singleRoot)
    {
        string rootTitle = rootTitles.GetValueOrDefault(rootId) ?? $"root-{rootId}";
        string basePath = singleRoot ? string.Empty : Slug.From(rootTitle) + "/";

        if (page.Id == rootId)
        {
            return new PageTarget(basePath + "00-overview.md", singleRoot ? "visao-geral" : Slug.From(rootTitles.GetValueOrDefault(rootId) ?? "raiz"));
        }

        int rootIndex = page.Ancestors.FindIndex(ancestor => ancestor.Id == rootId);
        IEnumerable<TdnAncestor> parents = rootIndex < 0 ? page.Ancestors : page.Ancestors.Skip(rootIndex + 1);
        List<string> segments = [.. parents.Select(ancestor => Slug.From(ancestor.Title))];

        string folder = segments.Count > 0 ? string.Join('/', segments) + "/" : string.Empty;
        string category = segments.Count > 0 ? segments[0] : Slug.From(rootTitles.GetValueOrDefault(rootId) ?? "raiz");
        return new PageTarget(basePath + folder + Slug.From(page.Title) + ".md", category);
    }

    /// <summary>Caminho relativo do .md ate <c>assets/images/&lt;slug-da-pagina&gt;/</c>.</summary>
    /// <param name="outputRoot">Pasta de saida.</param>
    /// <param name="filePath">Arquivo .md da pagina.</param>
    /// <param name="pageTitle">Titulo da pagina.</param>
    public static string ImagePrefix(string outputRoot, string filePath, string pageTitle)
    {
        string imagesDir = Path.Combine(outputRoot, "assets", "images", Slug.From(pageTitle));
        return Path.GetRelativePath(Path.GetDirectoryName(filePath)!, imagesDir).Replace('\\', '/') + "/";
    }

    /// <summary>
    /// Preenche os placeholders <c>{nome}</c> conhecidos numa passada so: o conteudo da pagina
    /// entra por ultimo sem ser reinterpretado, entao chaves no texto do TDN nao quebram nada.
    /// </summary>
    public static string FillTemplate(string template, IReadOnlyDictionary<string, string> values)
        => Placeholder().Replace(template, match => values.TryGetValue(match.Groups[1].Value, out string? value) ? value : match.Value);

    private static string ConvertBody(TdnDump dump, TdnPage page, string title, Dictionary<string, string> attachmentFiles, string imagePrefix)
    {
        string body = page.BodyStorage ?? string.Empty;
        string content;
        try
        {
            string html = StorageFormatNormalizer.Normalize(StorageFormatNormalizer.ResolveIncludes(body, dump.Includes, title));
            content = new StorageMarkdownConverter(dump.BaseUrl, attachmentFiles, imagePrefix).Convert(html);
        }
        catch (Exception exception)
        {
            content = $"_Erro ao converter HTML: {exception.Message}_\n\n_HTML bruto preservado abaixo:_\n\n```html\n{(body.Length > 5000 ? body[..5000] : body)}\n```";
        }

        return string.IsNullOrWhiteSpace(content)
            ? "_(Pagina TDN sem corpo textual extraivel — verificar diretamente na TDN.)_"
            : content;
    }

    private static List<string> RootIds(TdnDump dump)
    {
        List<string> ids = dump.RootIds.Count > 0 ? dump.RootIds : dump.RootId is null ? [] : [dump.RootId];
        return [.. ids.Where(id => !string.IsNullOrEmpty(id))];
    }

    private static Dictionary<string, Dictionary<string, string>> IndexAttachments(IEnumerable<TdnAttachment> attachments)
    {
        Dictionary<string, Dictionary<string, string>> index = [];
        foreach (TdnAttachment attachment in attachments)
        {
            string pageId = attachment.PageId ?? string.Empty;
            string title = attachment.Title ?? $"att-{attachment.Id}";
            if (!index.TryGetValue(pageId, out Dictionary<string, string>? files))
            {
                files = [];
                index[pageId] = files;
            }

            files[title] = Slug.FileName(title, attachment.Id ?? "x");
        }

        return index;
    }

    private static string DatePart(string? iso)
    {
        if (string.IsNullOrEmpty(iso))
        {
            return "indisponivel";
        }

        Match date = IsoDate().Match(iso);
        return date.Success ? date.Groups[1].Value : iso;
    }

    [GeneratedRegex(@"\{(titulo|categoria|pasta_arquivo|url_tdn|data_iso|slug|referencias_extras|conteudo)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^(\d{4}-\d{2}-\d{2})")]
    private static partial Regex IsoDate();
}

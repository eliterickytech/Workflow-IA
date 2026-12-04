using System.Text;
using System.Text.RegularExpressions;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>
/// Converte o storage format (ja normalizado) em Markdown, preservando titulos, listas,
/// tabelas, blocos de codigo, links e imagens.
///
/// <para>Diferenca deliberada para o convert.py: marcacao dentro de celula de tabela
/// (negrito, link, imagem) fica na celula. No Python ela ia para o fluxo principal e aparecia
/// solta antes da tabela, enquanto a celula ficava so com o texto. E lista aninhada nao abre
/// linha em branco antes de si: no Python abria, e a lista externa virava lista "solta", com
/// cada item renderizado como paragrafo.</para>
/// </summary>
internal sealed partial class StorageMarkdownConverter
{
    private static readonly Dictionary<string, string> HeaderLevels = new()
    {
        ["h1"] = "#",
        ["h2"] = "##",
        ["h3"] = "###",
        ["h4"] = "####",
        ["h5"] = "#####",
        ["h6"] = "######",
    };

    private readonly string _baseUrl;
    private readonly IReadOnlyDictionary<string, string> _attachmentFiles;
    private readonly string _imagePrefix;

    private readonly StringBuilder _output = new();
    private readonly List<string> _stack = [];
    private readonly List<(string Kind, int Counter)> _lists = [];
    private readonly List<string> _linkTargets = [];
    private List<StringBuilder> _row = [];
    private List<List<StringBuilder>> _tableRows = [];
    private int _preDepth;
    private int _tableDepth;

    /// <param name="baseUrl">Base usada para completar links relativos.</param>
    /// <param name="attachmentFiles">Nome seguro no disco de cada anexo da pagina, pelo nome original.</param>
    /// <param name="imagePrefix">Caminho relativo do .md ate a pasta de imagens da pagina, terminado em "/".</param>
    public StorageMarkdownConverter(string baseUrl, IReadOnlyDictionary<string, string> attachmentFiles, string imagePrefix)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _attachmentFiles = attachmentFiles;
        _imagePrefix = imagePrefix;
    }

    /// <summary>Converte o HTML inteiro e devolve o Markdown.</summary>
    /// <param name="html">Storage format normalizado.</param>
    public string Convert(string html)
    {
        foreach (HtmlToken token in HtmlTokenizer.Tokenize(html))
        {
            switch (token.Kind)
            {
                case EHtmlTokenKind.StartTag:
                    OnStart(token.Value, token.Attributes!);
                    break;
                case EHtmlTokenKind.EndTag:
                    OnEnd(token.Value);
                    break;
                default:
                    Append(token.Value);
                    break;
            }
        }

        return BlankLines().Replace(_output.ToString(), "\n\n").Trim();
    }

    private bool InCell => _tableDepth > 0 && _row.Count > 0 && (_stack.Contains("td") || _stack.Contains("th"));

    private string? Top => _stack.Count > 0 ? _stack[^1] : null;

    private void Append(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (InCell)
        {
            _row[^1].Append(text);
            return;
        }

        _output.Append(text);
    }

    private void OnStart(string tag, IReadOnlyDictionary<string, string> attributes)
    {
        if (HeaderLevels.TryGetValue(tag, out string? marker))
        {
            Append($"\n\n{marker} ");
            _stack.Add(tag);
            return;
        }

        switch (tag)
        {
            case "p":
                Append("\n\n");
                _stack.Add(tag);
                return;
            case "br":
                Append("  \n");
                return;
            case "hr":
                Append("\n\n---\n\n");
                return;
            case "strong" or "b":
                Append("**");
                _stack.Add("strong");
                return;
            case "em" or "i":
                Append("*");
                _stack.Add("em");
                return;
            case "u":
                _stack.Add("u");
                return;
            case "code":
                if (_preDepth == 0)
                {
                    Append("`");
                }

                _stack.Add("code");
                return;
            case "pre":
                _preDepth++;
                Append("\n\n```\n");
                _stack.Add("pre");
                return;
            case "blockquote":
                Append("\n\n> ");
                _stack.Add("blockquote");
                return;
            case "ul" or "ol":
                if (_lists.Count == 0)
                {
                    Append("\n");
                }

                _lists.Add((tag, 0));
                _stack.Add(tag);
                return;
            case "li":
                if (_lists.Count > 0)
                {
                    _lists[^1] = (_lists[^1].Kind, _lists[^1].Counter + 1);
                }

                Append("\n" + ListPrefix());
                _stack.Add("li");
                return;
            case "table":
                _tableDepth++;
                _tableRows = [];
                _stack.Add("table");
                return;
            case "tr":
                _row = [];
                _stack.Add("tr");
                return;
            case "th" or "td":
                _row.Add(new StringBuilder());
                _stack.Add(tag);
                return;
            case "a":
                string href = attributes.TryGetValue("href", out string? value) ? value : string.Empty;
                _linkTargets.Add(href.StartsWith('/') ? _baseUrl + href : href);
                Append("[");
                _stack.Add("a");
                return;
            case "img":
                string alt = attributes.TryGetValue("alt", out string? altText) && altText.Length > 0 ? altText
                    : attributes.TryGetValue("title", out string? titleText) ? titleText
                    : string.Empty;
                Append($"![{alt}]({ResolveImage(attributes.TryGetValue("src", out string? src) ? src : string.Empty)})");
                return;
        }

        if (tag.StartsWith("ac:", StringComparison.Ordinal) || tag.StartsWith("ri:", StringComparison.Ordinal))
        {
            return;
        }

        _stack.Add(tag);
    }

    private void OnEnd(string tag)
    {
        string? top = Top;
        if (HeaderLevels.ContainsKey(tag) && top == tag)
        {
            Pop();
            Append("\n\n");
            return;
        }

        switch (tag)
        {
            case "p" when top == "p":
            case "blockquote" when top == "blockquote":
                Pop();
                Append("\n\n");
                return;
            case "strong" or "b" when top == "strong":
                Pop();
                Append("**");
                return;
            case "em" or "i" when top == "em":
                Pop();
                Append("*");
                return;
            case "code" when top == "code":
                Pop();
                if (_preDepth == 0)
                {
                    Append("`");
                }

                return;
            case "pre" when top == "pre":
                Pop();
                _preDepth--;
                Append("\n```\n\n");
                return;
            case "ul" or "ol" when top is "ul" or "ol":
                Pop();
                _lists.RemoveAt(_lists.Count - 1);
                if (_lists.Count == 0)
                {
                    Append("\n");
                }

                return;
            case "table" when top == "table":
                Pop();
                _tableDepth--;
                RenderTable();
                return;
            case "tr" when top == "tr":
                Pop();
                if (_row.Count > 0)
                {
                    _tableRows.Add(_row);
                }

                _row = [];
                return;
            case "a" when top == "a":
                Pop();
                string href = _linkTargets.Count > 0 ? _linkTargets[^1] : string.Empty;
                if (_linkTargets.Count > 0)
                {
                    _linkTargets.RemoveAt(_linkTargets.Count - 1);
                }

                Append($"]({href})");
                return;
        }

        if (top == tag)
        {
            Pop();
        }
    }

    private void Pop() => _stack.RemoveAt(_stack.Count - 1);

    private string ListPrefix()
    {
        if (_lists.Count == 0)
        {
            return string.Empty;
        }

        string indent = new(' ', (_lists.Count - 1) * 2);
        (string kind, int counter) = _lists[^1];
        return kind == "ol" ? $"{indent}{counter}. " : $"{indent}- ";
    }

    /// <summary>
    /// Troca o src por caminho local quando e anexo da pagina (esquema proprio da normalizacao
    /// ou URL de download do Confluence). URL absoluta de fora fica como esta.
    /// </summary>
    private string ResolveImage(string src)
    {
        if (src.Length == 0)
        {
            return string.Empty;
        }

        if (src.StartsWith(StorageFormatNormalizer.AttachmentScheme, StringComparison.Ordinal))
        {
            return LocalImage(src[StorageFormatNormalizer.AttachmentScheme.Length..]);
        }

        Match download = DownloadPath().Match(src.TrimStart('/'));
        if (download.Success)
        {
            return LocalImage(Uri.UnescapeDataString(download.Groups[1].Value));
        }

        return src.StartsWith('/') ? _baseUrl + src : src;
    }

    private string LocalImage(string fileName)
        => _imagePrefix + (_attachmentFiles.TryGetValue(fileName, out string? safe) ? safe : Slug.FileName(fileName));

    private void RenderTable()
    {
        if (_tableRows.Count == 0)
        {
            return;
        }

        int columns = _tableRows.Max(row => row.Count);
        List<string[]> rows = [.. _tableRows.Select(row => Enumerable.Range(0, columns)
            .Select(index => index < row.Count ? Cell(row[index].ToString()) : string.Empty)
            .ToArray())];

        StringBuilder table = new("\n\n");
        table.Append("| ").Append(string.Join(" | ", rows[0])).Append(" |\n");
        table.Append("| ").Append(string.Join(" | ", Enumerable.Repeat("---", columns))).Append(" |\n");
        foreach (string[] row in rows.Skip(1))
        {
            table.Append("| ").Append(string.Join(" | ", row)).Append(" |\n");
        }

        _tableRows = [];
        Append(table.Append('\n').ToString());
    }

    private static string Cell(string text)
        => CellWhitespace().Replace(text.Trim().Replace("\n", " "), " ").Replace("|", "\\|");

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();

    [GeneratedRegex(@"^download/attachments/\d+/([^/?#]+)")]
    private static partial Regex DownloadPath();

    [GeneratedRegex(" {2,}")]
    private static partial Regex CellWhitespace();
}

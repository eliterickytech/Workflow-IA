using System.Text.RegularExpressions;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>
/// Reescreve as macros do storage format do Confluence que carregam conteudo em HTML comum,
/// antes da conversao para Markdown.
/// </summary>
internal static partial class StorageFormatNormalizer
{
    /// <summary>Prefixo dos src de imagem que apontam para um anexo da propria pagina.</summary>
    public const string AttachmentScheme = "confluence-att://";

    /// <summary>
    /// Aplica as tres reescritas: <c>ac:image</c> vira <c>img</c>, <c>ac:plain-text-body</c>
    /// vira <c>pre</c> e <c>ac:link</c> vira ancora (ou so o rotulo, sem espaco para montar a URL).
    /// </summary>
    /// <param name="html">Storage format da pagina.</param>
    public static string Normalize(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return html ?? string.Empty;
        }

        html = AcImage().Replace(html, ReplaceImage);
        html = AcPlainBody().Replace(html, ReplacePlainBody);
        return AcLink().Replace(html, ReplaceLink);
    }

    /// <summary>
    /// Troca a macro include pelo corpo da pagina referenciada, quando o dump o traz.
    ///
    /// <para>Parte da referencia AdvPL e casca: a pagina do espaco de produto so aponta para o
    /// homonimo no espaco <c>tec</c>, onde estao assinatura, parametros e exemplos. Alvo
    /// ausente mantem a macro, para nao esconder que ha conteudo a buscar.</para>
    /// </summary>
    /// <param name="html">Storage format da pagina.</param>
    /// <param name="includes">Corpos por chave "espaco::titulo".</param>
    /// <param name="pageTitle">Titulo usado quando a macro nao cita titulo.</param>
    public static string ResolveIncludes(string? html, IReadOnlyDictionary<string, string>? includes, string pageTitle)
    {
        if (string.IsNullOrEmpty(html) || includes is null || includes.Count == 0)
        {
            return html ?? string.Empty;
        }

        return AcInclude().Replace(html, match =>
        {
            Match reference = RiPageReference().Match(match.Groups[1].Value);
            if (!reference.Success)
            {
                return match.Value;
            }

            string title = reference.Groups[2].Value.Length > 0 ? reference.Groups[2].Value : pageTitle;
            return includes.TryGetValue($"{reference.Groups[1].Value}::{title}", out string? body) && !string.IsNullOrEmpty(body)
                ? body
                : match.Value;
        });
    }

    private static string ReplaceImage(Match match)
    {
        string attributes = match.Groups[1].Value;
        string body = match.Groups[2].Value;
        Match alt = AcAlt().Match(attributes);
        Match title = AcTitle().Match(attributes);

        Match fileName = RiFileName().Match(body);
        if (fileName.Success)
        {
            string text = alt.Success ? alt.Groups[1].Value : title.Success ? title.Groups[1].Value : fileName.Groups[1].Value;
            return $"<img src=\"{AttachmentScheme}{fileName.Groups[1].Value}\" alt=\"{text.Replace("\"", "&quot;")}\" />";
        }

        Match url = RiUrl().Match(body);
        if (url.Success)
        {
            return $"<img src=\"{url.Groups[1].Value}\" alt=\"{(alt.Success ? alt.Groups[1].Value : "imagem")}\" />";
        }

        return match.Value;
    }

    /// <summary>
    /// O corpo das macros code e noformat vem em CDATA, que o parser descarta. Reescapar o
    /// conteudo e necessario porque o parser decodifica entidades no texto.
    /// </summary>
    private static string ReplacePlainBody(Match match)
    {
        string raw = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        return $"<pre>{raw.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")}</pre>";
    }

    /// <summary>
    /// O alvo do link mora em atributo (<c>ri:content-title</c>), nao no corpo: deixar a macro
    /// passar como texto gerava frase decapitada ("Ver ."). Sem space-key nao ha URL confiavel,
    /// entao sai so o rotulo.
    /// </summary>
    private static string ReplaceLink(Match match)
    {
        string inner = match.Groups[1].Value;
        Match labelMatch = AcLinkLabel().Match(inner);
        Match title = RiContentTitle().Match(inner);
        Match file = RiFileName().Match(inner);

        string? label = labelMatch.Success
            ? labelMatch.Groups[1].Success ? labelMatch.Groups[1].Value : labelMatch.Groups[2].Value
            : null;
        if (string.IsNullOrEmpty(label))
        {
            label = title.Success && title.Groups[1].Value.Length > 0 ? title.Groups[1].Value
                : file.Success ? file.Groups[1].Value
                : null;
        }

        if (string.IsNullOrEmpty(label))
        {
            return match.Value;
        }

        Match space = RiSpaceKey().Match(inner);
        if (space.Success && title.Success && title.Groups[1].Value.Length > 0)
        {
            string target = Uri.EscapeDataString(title.Groups[1].Value.Replace(' ', '+')).Replace("%2B", "+");
            return $"<a href=\"{TdnClient.DefaultBaseUrl}/display/{space.Groups[1].Value}/{target}\">{label}</a>";
        }

        return label;
    }

    [GeneratedRegex(@"<ac:image\b([^>]*)>(.*?)</ac:image>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex AcImage();

    [GeneratedRegex(@"<ac:plain-text-body>\s*(?:<!\[CDATA\[(.*?)\]\]>|(.*?))\s*</ac:plain-text-body>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex AcPlainBody();

    [GeneratedRegex(@"<ac:link\b[^>]*>(.*?)</ac:link>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex AcLink();

    [GeneratedRegex(@"<ac:plain-text-link-body>\s*(?:<!\[CDATA\[(.*?)\]\]>|(.*?))\s*</ac:plain-text-link-body>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex AcLinkLabel();

    [GeneratedRegex("ri:content-title=\"([^\"]*)\"")]
    private static partial Regex RiContentTitle();

    [GeneratedRegex("ri:space-key=\"([^\"]+)\"")]
    private static partial Regex RiSpaceKey();

    [GeneratedRegex("ri:filename=\"([^\"]+)\"")]
    private static partial Regex RiFileName();

    [GeneratedRegex("ri:value=\"([^\"]+)\"")]
    private static partial Regex RiUrl();

    [GeneratedRegex("ac:alt=\"([^\"]+)\"")]
    private static partial Regex AcAlt();

    [GeneratedRegex("ac:title=\"([^\"]+)\"")]
    private static partial Regex AcTitle();

    [GeneratedRegex("<ac:structured-macro[^>]*ac:name=\"(?:include|excerpt-include)\"[^>]*>(.*?)</ac:structured-macro>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex AcInclude();

    [GeneratedRegex("ri:space-key=\"([^\"]+)\"\\s+ri:content-title=\"([^\"]*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex RiPageReference();
}

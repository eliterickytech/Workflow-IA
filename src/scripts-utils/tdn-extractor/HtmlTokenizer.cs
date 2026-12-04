using System.Net;
using System.Text.RegularExpressions;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>Tipo de um token do HTML.</summary>
internal enum EHtmlTokenKind
{
    Text,
    StartTag,
    EndTag,
}

/// <summary>Token do HTML: texto ja decodificado, ou tag com nome em minusculas.</summary>
/// <param name="Kind">Tipo do token.</param>
/// <param name="Value">Texto (para <see cref="EHtmlTokenKind.Text"/>) ou nome da tag.</param>
/// <param name="Attributes">Atributos da tag de abertura, com valores decodificados.</param>
internal sealed record HtmlToken(EHtmlTokenKind Kind, string Value, IReadOnlyDictionary<string, string>? Attributes = null);

/// <summary>
/// Tokenizador de HTML suficiente para o storage format do Confluence. Segue o comportamento
/// do html.parser do Python que o conversor usava: comentarios, declaracoes e secoes CDATA
/// sao descartados, e tag auto-fechada gera abertura seguida de fechamento.
/// </summary>
internal static partial class HtmlTokenizer
{
    /// <summary>Quebra o HTML em tokens, na ordem do documento.</summary>
    /// <param name="html">HTML de entrada.</param>
    public static IEnumerable<HtmlToken> Tokenize(string html)
    {
        int position = 0;
        while (position < html.Length)
        {
            int open = html.IndexOf('<', position);
            if (open < 0)
            {
                yield return Text(html[position..]);
                yield break;
            }

            if (open > position)
            {
                yield return Text(html[position..open]);
            }

            if (Skip(html, open, "<!--", "-->", out int next)
                || Skip(html, open, "<![CDATA[", "]]>", out next)
                || Skip(html, open, "<!", ">", out next)
                || Skip(html, open, "<?", ">", out next))
            {
                position = next;
                continue;
            }

            Match tag = Tag().Match(html, open);
            if (!tag.Success || tag.Index != open)
            {
                yield return Text("<");
                position = open + 1;
                continue;
            }

            string name = tag.Groups["name"].Value.ToLowerInvariant();
            if (tag.Groups["close"].Success)
            {
                yield return new HtmlToken(EHtmlTokenKind.EndTag, name);
            }
            else
            {
                yield return new HtmlToken(EHtmlTokenKind.StartTag, name, ParseAttributes(tag.Groups["attributes"].Value));
                if (tag.Groups["self"].Success)
                {
                    yield return new HtmlToken(EHtmlTokenKind.EndTag, name);
                }
            }

            position = open + tag.Length;
        }
    }

    private static HtmlToken Text(string raw) => new(EHtmlTokenKind.Text, WebUtility.HtmlDecode(raw));

    private static bool Skip(string html, int open, string start, string end, out int next)
    {
        next = open;
        if (string.CompareOrdinal(html, open, start, 0, start.Length) != 0)
        {
            return false;
        }

        int close = html.IndexOf(end, open + start.Length, StringComparison.Ordinal);
        next = close < 0 ? html.Length : close + end.Length;
        return true;
    }

    private static Dictionary<string, string> ParseAttributes(string text)
    {
        Dictionary<string, string> attributes = new(StringComparer.OrdinalIgnoreCase);
        foreach (Match attribute in Attribute().Matches(text))
        {
            string value = attribute.Groups["dq"].Success ? attribute.Groups["dq"].Value
                : attribute.Groups["sq"].Success ? attribute.Groups["sq"].Value
                : attribute.Groups["bare"].Value;
            attributes.TryAdd(attribute.Groups["name"].Value.ToLowerInvariant(), WebUtility.HtmlDecode(value));
        }

        return attributes;
    }

    [GeneratedRegex("""<(?<close>/)?(?<name>[A-Za-z][^\s/>]*)(?<attributes>(?:"[^"]*"|'[^']*'|[^'">])*?)(?<self>/)?>""")]
    private static partial Regex Tag();

    [GeneratedRegex("""(?<name>[^\s=/>"']+)(?:\s*=\s*(?:"(?<dq>[^"]*)"|'(?<sq>[^']*)'|(?<bare>[^\s>]+)))?""")]
    private static partial Regex Attribute();
}

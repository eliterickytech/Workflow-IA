using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>
/// Nomes de arquivo e de pasta em kebab-case ASCII, derivados dos titulos do TDN.
///
/// <para>Uma implementacao so, usada pelo download e pela conversao. Nos scripts Python cada
/// etapa tinha a sua: a do download preservava pontos e a da conversao nao, entao uma pagina
/// chamada "Versao 12.1" baixava as imagens em <c>versao-12.1/</c> e o Markdown apontava para
/// <c>versao-12-1/</c>. A imagem existia e o link quebrava.</para>
/// </summary>
internal static partial class Slug
{
    /// <summary>
    /// Converte um titulo em slug: sem acento, minusculo, tudo que nao e letra ou digito vira
    /// hifen, sem hifen nas pontas e com no maximo <paramref name="maxLength"/> caracteres.
    /// </summary>
    /// <param name="text">Titulo de origem.</param>
    /// <param name="maxLength">Tamanho maximo do resultado.</param>
    public static string From(string? text, int maxLength = 80)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "untitled";
        }

        string decomposed = text.Normalize(NormalizationForm.FormKD);
        StringBuilder builder = new(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        string slug = NonAlphanumeric().Replace(builder.ToString().ToLowerInvariant(), "-").Trim('-');
        if (slug.Length == 0)
        {
            return "untitled";
        }

        return slug.Length > maxLength ? slug[..maxLength].TrimEnd('-') : slug;
    }

    /// <summary>
    /// Nome de arquivo seguro para um anexo: slug do nome e extensao reduzida a letras e
    /// digitos. Sem titulo, usa o id do anexo.
    /// </summary>
    /// <param name="title">Nome do anexo no Confluence.</param>
    /// <param name="fallbackId">Id usado quando nao ha nome.</param>
    public static string FileName(string? title, string? fallbackId = "x")
    {
        if (string.IsNullOrEmpty(title))
        {
            return $"attachment-{fallbackId}.bin";
        }

        int dot = title.LastIndexOf('.');
        string baseName = dot < 0 ? title : title[..dot];
        string extension = dot < 0 ? string.Empty : title[(dot + 1)..];

        string baseSlug = From(baseName, 60);
        string extensionSlug = NonAlphanumeric().Replace(extension.ToLowerInvariant(), string.Empty);
        if (extensionSlug.Length > 10)
        {
            extensionSlug = extensionSlug[..10];
        }

        return extensionSlug.Length > 0 ? $"{baseSlug}.{extensionSlug}" : baseSlug;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();
}

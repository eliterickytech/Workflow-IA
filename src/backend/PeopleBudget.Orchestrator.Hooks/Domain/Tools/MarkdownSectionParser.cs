using System.Text;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Utilitario puro de parsing de markdown compartilhado pelos validadores de
/// qualidade (substitui os <c>normalize</c>/<c>section_body</c>/<c>split_blocks</c>
/// duplicados nos .py). Sem IO. A normalizacao de acentos e feita por mapa manual
/// (nao <c>String.Normalize</c>) para ser deterministica sob InvariantGlobalization
/// + Native AOT.
/// </summary>
public static class MarkdownSectionParser
{
  /// <summary>Remove acentos (PT-BR) e baixa a caixa — para casar secoes/rotulos
  /// de forma tolerante a diacriticos.</summary>
  public static string Normalize(string text)
  {
    if (string.IsNullOrEmpty(text)) return string.Empty;
    var sb = new StringBuilder(text.Length);
    foreach (var ch in text)
      sb.Append(Deaccent(ch));
    return sb.ToString().ToLowerInvariant();
  }

  private static char Deaccent(char ch) => ch switch
  {
    'á' or 'à' or 'â' or 'ã' or 'ä' or 'å' => 'a',
    'é' or 'è' or 'ê' or 'ë' => 'e',
    'í' or 'ì' or 'î' or 'ï' => 'i',
    'ó' or 'ò' or 'ô' or 'õ' or 'ö' => 'o',
    'ú' or 'ù' or 'û' or 'ü' => 'u',
    'ç' => 'c',
    'ñ' => 'n',
    'Á' or 'À' or 'Â' or 'Ã' or 'Ä' or 'Å' => 'A',
    'É' or 'È' or 'Ê' or 'Ë' => 'E',
    'Í' or 'Ì' or 'Î' or 'Ï' => 'I',
    'Ó' or 'Ò' or 'Ô' or 'Õ' or 'Ö' => 'O',
    'Ú' or 'Ù' or 'Û' or 'Ü' => 'U',
    'Ç' => 'C',
    'Ñ' => 'N',
    _ => ch,
  };

  /// <summary>
  /// Existe um header <c>## Secao</c> / <c>### Secao</c> / <c>## N. Secao</c>?
  /// Casamento tolerante a acentos e caixa (equivalente ao regex do
  /// <c>sdd_completeness.py</c>).
  /// </summary>
  public static bool HasSection(string text, string section)
  {
    var normText = Normalize(text);
    var normSection = Normalize(section);
    var pattern = @"^#{2,4}\s+(?:\d+(?:\.\d+)*\.?\s*)?" + Regex.Escape(normSection);
    return Regex.IsMatch(normText, pattern, RegexOptions.Multiline);
  }

  /// <summary>
  /// Corpo de uma secao a partir do seu header (ate o proximo header de nivel
  /// igual ou superior). Retorna null se a secao nao existir. Casamento por
  /// substring normalizada do titulo (equivalente ao <c>section_body</c> do
  /// <c>lessons_learned_quality.py</c>).
  /// </summary>
  public static string? SectionBody(string text, string headingSubstring)
  {
    var lines = text.Replace("\r\n", "\n").Split('\n');
    var target = Normalize(headingSubstring);
    var body = new StringBuilder();
    var capturing = false;
    var captureLevel = 0;

    foreach (var line in lines)
    {
      var header = HeaderLevel(line);
      if (header > 0)
      {
        var title = Normalize(line.TrimStart('#', ' '));
        if (!capturing)
        {
          if (title.Contains(target, StringComparison.Ordinal))
          {
            capturing = true;
            captureLevel = header;
          }
        }
        else if (header <= captureLevel)
        {
          break;
        }
        else
        {
          body.Append(line).Append('\n');
        }
      }
      else if (capturing)
      {
        body.Append(line).Append('\n');
      }
    }

    return capturing ? body.ToString().Trim() : null;
  }

  /// <summary>Nivel do header markdown da linha (numero de '#'), ou 0 se nao for header.</summary>
  public static int HeaderLevel(string line)
  {
    var trimmed = line.TrimStart();
    var count = 0;
    while (count < trimmed.Length && trimmed[count] == '#') count++;
    return count > 0 && count < trimmed.Length && trimmed[count] == ' ' ? count : 0;
  }

  /// <summary>Quantidade de linhas de bullet (- ou *) no texto.</summary>
  public static int CountBullets(string text)
  {
    var n = 0;
    foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
    {
      var t = line.TrimStart();
      if (t.StartsWith("- ", StringComparison.Ordinal) || t.StartsWith("* ", StringComparison.Ordinal))
        n++;
    }
    return n;
  }
}

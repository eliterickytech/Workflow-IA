using System.Text;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Regra pura da validacao de qualidade do documento de Licoes Aprendidas escrito
/// pelo Product Owner Final (porta do <c>lessons_learned_quality.py</c>). Verifica
/// tamanho minimo, mencao a ISSUE no cabecalho, 4 secoes obrigatorias com corpo,
/// ausencia de placeholders do template, itens em "O Que Funcionou Bem", status em
/// "Criterios de Aceite" e uma heuristica anti copy-paste do template. Sem IO.
/// </summary>
public static class LessonsLearnedQualityRule
{
  private const int MinCharsTotal = 1500;
  private const int MinCharsPerKeySection = 100;

  private static readonly string[] RequiredSections =
  [
    "Resumo da Implementacao",
    "Criterios de Aceite",
    "O Que Funcionou Bem",
    "O Que Nao Funcionou",
  ];

  private static readonly string[] Placeholders =
  [
    "[CÓDIGO DA ISSUE]",
    "[Código e título]",
    "[Número]",
    "[Lista de módulos impactados]",
    "[O QUE o usuário precisa e POR QUE]",
    "[Problema atual]",
    "[Valor de negócio]",
    "[Entidade]",
    "[Nome do Critério]",
    "[contexto inicial]",
    "[ação realizada]",
    "[resultado esperado]",
  ];

  private static readonly string[] TemplatePhrases =
    ["**Decisao**", "**Vantagens**", "**Evidencia**", "**Licao**"];

  /// <summary>Avalia o texto do documento contra a ISSUE informada e devolve o
  /// relatorio ja formatado. 1 = reprovado; 0 = ok (pode ter WARN).</summary>
  public static ValidationResult Evaluate(string text, string issue)
  {
    var result = new ValidationResult();

    var stripped = text.Trim();
    if (stripped.Length < MinCharsTotal)
    {
      result.Line($"[FAIL] tamanho total {stripped.Length} chars (minimo {MinCharsTotal})");
      result.Line("       Licoes muito curtas nao tem valor - descrever decisoes concretas + evidencias.");
      result.MarkFailed();
    }
    else
    {
      result.Line($"[OK  ] tamanho total: {stripped.Length} chars");
    }

    var head = text.Length <= 500 ? text : text[..500];
    if (head.Contains(issue, StringComparison.Ordinal))
      result.Line($"[OK  ] cabecalho menciona ISSUE {issue}");
    else
    {
      result.Line($"[FAIL] cabecalho nao menciona ISSUE {issue}");
      result.MarkFailed();
    }

    result.Line("");
    result.Line("  Secoes obrigatorias:");
    var sectionBodies = new Dictionary<string, string?>(StringComparer.Ordinal);
    foreach (var section in RequiredSections)
    {
      var body = MarkdownSectionParser.SectionBody(text, section);
      sectionBodies[section] = body;
      if (body is null)
      {
        result.Line($"    [FAIL] '{section}' ausente");
        result.MarkFailed();
      }
      else if (body.Length < MinCharsPerKeySection)
      {
        result.Line($"    [FAIL] '{section}' presente mas vazia ({body.Length} chars)");
        result.MarkFailed();
      }
      else
      {
        result.Line($"    [OK  ] '{section}' ({body.Length} chars)");
      }
    }

    var placeholdersFound = new List<string>();
    foreach (var placeholder in Placeholders)
    {
      if (text.Contains(placeholder, StringComparison.Ordinal))
        placeholdersFound.Add(placeholder);
    }
    if (placeholdersFound.Count > 0)
    {
      var preview = string.Join(", ", placeholdersFound.Take(3).Select(AsciiFold));
      result.Line("");
      result.Line($"  [WARN] placeholders ainda presentes (pode ser exemplo): {preview}...");
      result.MarkWarned();
    }

    var fbBody = sectionBodies.GetValueOrDefault("O Que Funcionou Bem");
    if (!string.IsNullOrEmpty(fbBody))
    {
      var subsections = Regex.Matches(fbBody, @"^###\s+", RegexOptions.Multiline).Count;
      var bullets = Regex.Matches(fbBody, @"^\s*[-*]\s+", RegexOptions.Multiline).Count;
      var totalItems = Math.Max(subsections, bullets);
      if (totalItems < 1)
      {
        result.Line("  [FAIL] 'O Que Funcionou Bem' sem itens - descrever ao menos 1 decisao");
        result.MarkFailed();
      }
      else
      {
        result.Line($"  [OK  ] 'O Que Funcionou Bem' tem {totalItems} item(s)");
      }
    }

    var caBody = sectionBodies.GetValueOrDefault("Criterios de Aceite");
    if (!string.IsNullOrEmpty(caBody))
    {
      var statusCount = Regex.Matches(
        caBody,
        @"(IMPLEMENTAD|PARCIAL|NAO\s*IMPLEMENTAD|ATENDID|REJEITAD)",
        RegexOptions.IgnoreCase).Count;
      if (statusCount < 1)
      {
        result.Line("  [FAIL] 'Criterios de Aceite' sem status - adicionar "
          + "IMPLEMENTADO/PARCIAL/NAO IMPLEMENTADO para cada CA");
        result.MarkFailed();
      }
      else
      {
        result.Line($"  [OK  ] 'Criterios de Aceite' com {statusCount} status declarado(s)");
      }
    }

    var templateCount = 0;
    foreach (var phrase in TemplatePhrases)
      templateCount += CountOccurrences(text, phrase);
    if (templateCount > 0)
      result.Line($"  [INFO] {templateCount} frase(s) de estrutura template detectada(s)");

    return result;
  }

  private static int CountOccurrences(string text, string sub)
  {
    if (string.IsNullOrEmpty(sub)) return 0;
    var count = 0;
    var idx = 0;
    while ((idx = text.IndexOf(sub, idx, StringComparison.Ordinal)) >= 0)
    {
      count++;
      idx += sub.Length;
    }
    return count;
  }

  private static string AsciiFold(string text)
  {
    var sb = new StringBuilder(text.Length);
    foreach (var ch in text)
      sb.Append(ch switch
      {
        'á' or 'à' or 'â' or 'ã' or 'ä' => 'a',
        'é' or 'è' or 'ê' or 'ë' => 'e',
        'í' or 'ì' or 'î' or 'ï' => 'i',
        'ó' or 'ò' or 'ô' or 'õ' or 'ö' => 'o',
        'ú' or 'ù' or 'û' or 'ü' => 'u',
        'ç' => 'c',
        'ñ' => 'n',
        'Á' or 'À' or 'Â' or 'Ã' or 'Ä' => 'A',
        'É' or 'È' or 'Ê' or 'Ë' => 'E',
        'Í' or 'Ì' or 'Î' or 'Ï' => 'I',
        'Ó' or 'Ò' or 'Ô' or 'Õ' or 'Ö' => 'O',
        'Ú' or 'Ù' or 'Û' or 'Ü' => 'U',
        'Ç' => 'C',
        'Ñ' => 'N',
        _ => ch,
      });
    return sb.ToString();
  }
}

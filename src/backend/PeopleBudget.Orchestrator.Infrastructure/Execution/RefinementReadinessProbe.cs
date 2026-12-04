using System.Globalization;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
namespace PeopleBudget.Orchestrator.Infrastructure.Execution;

/// <summary>
/// Implementacao da sonda de prontidao do refinamento (RIC-233).
///
/// <para>Duas leituras baratas: o campo <c>aderencia_refinamento</c> que um step anterior ja
/// gravou no agregado, e a existencia do pacote SDD em disco. Nenhuma chamada de rede,
/// nenhuma ida ao banco — a decisao precisa caber antes de montar o prompt.</para>
/// </summary>
public sealed class RefinementReadinessProbe : IRefinementReadinessProbe
{
  /// <summary>Campo que os agentes emitem com a nota de aderencia. O nome e o mesmo que as
  /// rotas condicionais do workflow ja usam para decidir se a mesa redonda e dispensavel —
  /// nao inventar um segundo nome para a mesma medida.</summary>
  public const string AdherenceField = "aderencia_refinamento";

  /// <summary>Documento cuja presenca define "ha pacote SDD". A `spec.md` e a ancora do
  /// quarteto: um pacote sem ela nao e aproveitavel, e os outros tres sozinhos nao dizem o
  /// que precisa existir.</summary>
  public const string AnchorDocument = "spec.md";

  private readonly ILogger<RefinementReadinessProbe> _logger;

  public RefinementReadinessProbe(ILogger<RefinementReadinessProbe> logger)
    => _logger = logger;

  public RefinementReadiness Probe(
    string? deliverablesPath,
    IReadOnlyList<IReadOnlyDictionary<string, IReadOnlyList<string>>?> previousStepFields)
  {
    try
    {
      if (string.IsNullOrWhiteSpace(deliverablesPath))
        return RefinementReadiness.None;

      var anchor = Path.Combine(deliverablesPath, AnchorDocument);
      if (!File.Exists(anchor) && !File.Exists(Path.Combine(deliverablesPath, "tecnico.md")))
        return RefinementReadiness.None;

      return new RefinementReadiness(true, ReadAdherence(previousStepFields), deliverablesPath);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(
        ex,
        "Falha ao sondar a prontidao do refinamento em {Path}. O step seguira pelo caminho completo.",
        deliverablesPath);

      return RefinementReadiness.None;
    }
  }

  public ActivityArtifacts ListArtifacts(string? deliverablesPath, int max = 40)
  {
    try
    {
      if (string.IsNullOrWhiteSpace(deliverablesPath) || !Directory.Exists(deliverablesPath))
        return ActivityArtifacts.Empty;

      var files = Directory
        .EnumerateFiles(deliverablesPath)
        .Select(path => new FileInfo(path))
        .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
        .ToList();

      var entries = files
        .Take(Math.Max(1, max))
        .Select(file => new ActivityArtifactEntry(file.Name, file.Length))
        .ToList();

      return new ActivityArtifacts(entries, files.Count);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(
        ex,
        "Falha ao inventariar {Path}. O prompt seguira sem a lista e o agente procurara sozinho.",
        deliverablesPath);

      return ActivityArtifacts.Empty;
    }
  }

  /// <summary>
  /// Primeira nota valida encontrada, do step mais recente para o mais antigo.
  ///
  /// <para>Vale a MAIS RECENTE, nao a maior nem a media: quando dois steps discordam — e
  /// discordaram na execucao de 09/08, o ProductOwner deu 90 e o SystemsArchitect deu 85 —
  /// quem viu o refinamento por ultimo viu tambem tudo o que foi levantado antes.</para>
  /// </summary>
  private static int? ReadAdherence(
    IReadOnlyList<IReadOnlyDictionary<string, IReadOnlyList<string>>?> previousStepFields)
  {
    foreach (var fields in previousStepFields)
    {
      if (fields is null || !fields.TryGetValue(AdherenceField, out var values))
        continue;

      foreach (var value in values)
      {
        if (TryReadPercentage(value, out var parsed))
          return parsed;
      }
    }

    return null;
  }

  /// <summary>
  /// Le a nota tolerando o que o modelo escreve de fato: `"90"`, `"90%"`, `" 90 "`.
  ///
  /// <para>Cultura invariante por decisao — em pt-BR, `TryParse` sem cultura le `"1.11"` como
  /// `111`, e uma nota mal lida aqui liga ou desliga um caminho inteiro do fluxo.</para>
  ///
  /// <para>Fora de 0 a 100 e descartado: nota impossivel e ruido, e tratar ruido como medida
  /// e pior do que nao ter medida nenhuma — sem nota, o step so faz o caminho completo.</para>
  /// </summary>
  private static bool TryReadPercentage(string? raw, out int value)
  {
    value = 0;
    if (string.IsNullOrWhiteSpace(raw))
      return false;

    var cleaned = raw.Trim().TrimEnd('%').Trim();

    if (!int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
      return false;

    if (parsed is < 0 or > 100)
      return false;

    value = parsed;
    return true;
  }
}

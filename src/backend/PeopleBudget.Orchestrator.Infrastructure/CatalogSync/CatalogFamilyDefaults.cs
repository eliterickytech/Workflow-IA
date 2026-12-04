using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Defaults de bootstrap das definicoes de familia (RIC-191). A politica continua
/// vivendo em catalog_families (ADR-001) — este mapa so alimenta o upsert-se-ausente
/// executado pelo modo Seed, para que uma familia nova entre em operacao pela propria
/// carga, sem exigir migration. Definicao ja existente NUNCA e alterada por aqui.
/// </summary>
public static class CatalogFamilyDefaults
{
  /// <summary>
  /// Direcao e gatilho de cada familia conhecida.
  ///
  /// <para><b>O gatilho de `activity-outputs` e `OnActivity`, nunca `Always`.</b> Um
  /// `Apply` reprojeta toda familia marcada como `Always`; com o gatilho errado, cada
  /// sincronizacao sobrescreveria os artefatos de TODAS as atividades abertas, apagando
  /// trabalho em andamento em silencio (RIC-233). Ate a RIC-264 isso acontecia a cada
  /// subida da API, sem clique nenhum.</para>
  /// </summary>
  private static readonly IReadOnlyDictionary<string, (string DisplayName, ESyncDirection Direction, ESyncTrigger Trigger)> Defaults =
    new Dictionary<string, (string, ESyncDirection, ESyncTrigger)>(StringComparer.OrdinalIgnoreCase)
    {
      [LessonsLearnedCatalogSyncFamily.FamilyName] = ("Licoes aprendidas das atividades", ESyncDirection.Bidirectional, ESyncTrigger.Always),
      ["catalog-files"] = ("Arquivos de catalogo (.ai)", ESyncDirection.DbToFile, ESyncTrigger.Always),
      [ActivityOutputsSyncFamily.FamilyName] =
        ("Artefatos de atividade (data/out)", ESyncDirection.DbToFile, ESyncTrigger.OnActivity),
      [BootstrapDocumentSyncFamily.FamilyName] =
        ("Bootstrap dos agentes por projeto (AGENTS.md)", ESyncDirection.DbToFile, ESyncTrigger.Always)
    };

  public static bool TryGet(string family, out (string DisplayName, ESyncDirection Direction, ESyncTrigger Trigger) defaults)
    => Defaults.TryGetValue(family, out defaults);
}

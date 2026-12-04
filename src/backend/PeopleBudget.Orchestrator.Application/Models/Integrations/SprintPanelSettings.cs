using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
namespace PeopleBudget.Orchestrator.Application.Models.Integrations;

/// <summary>
/// Configuracao do Painel Jira por projeto. Vive em
/// <c>project_settings.sprintPanel</c> e e editavel na tela de settings — nomes de
/// status mudam por board e nao podem virar migration.
/// </summary>
/// <param name="ProjectKey">Chave do projeto no Jira (ex.: DRHOPERACAO).</param>
/// <param name="StatusMap">Bucket -> nomes de status do board. Chaves em
/// <see cref="DTOs.SprintPanelBuckets"/>.</param>
/// <param name="ReworkIssueTypes">Tipos de issue que representam retrabalho.</param>
/// <param name="ReworkOriginLinkTypes">Tipos de vinculo que apontam para a issue de
/// origem. Vazio significa aceitar qualquer vinculo.</param>
/// <param name="StalledAfterBusinessDays">Dias uteis sem transicao para marcar parada.</param>
/// <param name="Teams">Times do filtro do cabecalho. Vazio cai em <see cref="DefaultTeams"/>.</param>
public sealed record SprintPanelSettings(
  string ProjectKey,
  IReadOnlyDictionary<string, IReadOnlyList<string>> StatusMap,
  IReadOnlyList<string> ReworkIssueTypes,
  IReadOnlyList<string> ReworkOriginLinkTypes,
  int StalledAfterBusinessDays,
  IReadOnlyList<SprintPanelTeam>? Teams = null)
{
  /// <summary>
  /// Boards do Jira de cada time (rapidView). Calculos e Performance dividem o projeto DRHCALCORC,
  /// por isso o time e o board, e nao o projeto. Sobrescrito por <c>project_settings.sprintPanel.teams</c>.
  /// </summary>
  public static IReadOnlyList<SprintPanelTeam> DefaultTeams { get; } =
  [
    new("operacoes", "Operações", [13703]),
    new("growth", "Growth", [12282]),
    new("calculos-experience", "Cálculos e Experience", [8993, 10947]),
    new("performance", "Performance", [13206]),
  ];

  /// <summary>Times configurados ou os padroes.</summary>
  public IReadOnlyList<SprintPanelTeam> EffectiveTeams => Teams is { Count: > 0 } ? Teams : DefaultTeams;

  /// <summary>Time pela chave; sem chave ou chave desconhecida, o primeiro (Operacoes, o board historico do painel).</summary>
  public SprintPanelTeam ResolveTeam(string? key)
    => EffectiveTeams.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase))
      ?? EffectiveTeams[0];

  /// <summary>Default derivado do board TRHO - Operacao, confirmado em
  /// /rest/api/2/search. Serve de ponto de partida: status fora do mapa aparecem
  /// como aviso na tela, nunca somem em silencio.</summary>
  public static SprintPanelSettings Default(string projectKey) => new(
    projectKey,
    new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
    {
      [DTOs.SprintPanelBuckets.Todo] = ["Backlog", "Comprometido", "Open", "A fazer"],
      [DTOs.SprintPanelBuckets.Development] = ["Em Andamento", "Em Desenvolvimento"],
      [DTOs.SprintPanelBuckets.CodeReview] = ["Em Code Review"],
      [DTOs.SprintPanelBuckets.Testing] = ["Em Teste de Aceitacao", "Em Teste de Aceitação"],
      [DTOs.SprintPanelBuckets.Done] = ["Concluido", "Concluído", "Closed"],
      [DTOs.SprintPanelBuckets.Excluded] = ["Cancelado", "Canceled", "Duplicate"],
    },
    ["Manutencao", "Manutenção", "Bug", "Defeito"],
    [],
    2);
}

/// <summary>Time do Painel Jira: nome exibido no filtro e os boards (rapidView) que ele cobre.</summary>
/// <param name="Key">Identificador estavel usado na URL.</param>
/// <param name="Name">Rotulo do combobox.</param>
/// <param name="BoardIds">Boards do Jira do time.</param>
public sealed record SprintPanelTeam(string Key, string Name, IReadOnlyList<long> BoardIds);

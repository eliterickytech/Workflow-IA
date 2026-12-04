namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Canal por onde a LLM de um usuario deve ser invocada. A decisao e do vinculo
/// (`users.projects[].llmProviders[]`): a chave de API tem precedencia sobre a CLI;
/// sem chave, cai na CLI quando a sessao esta autenticada no host. `None` = nao ha
/// como executar (nem chave, nem CLI autenticada).
/// </summary>
public enum ELlmChannel
{
  /// <summary>Nenhum canal utilizavel: sem apiToken e sem CLI autenticada.</summary>
  None = 0,

  /// <summary>Invocar via chave de API (apiToken cifrado no vinculo).</summary>
  ApiKey = 1,

  /// <summary>Invocar via CLI do provider (sessao instalada e autenticada no host).</summary>
  Cli = 2,
}

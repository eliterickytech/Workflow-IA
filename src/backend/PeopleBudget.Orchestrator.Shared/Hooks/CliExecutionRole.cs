namespace PeopleBudget.Orchestrator.Shared.Hooks;

/// <summary>
/// Quem esta agindo dentro de um spawn de CLI: o agente do passo e a ISSUE da atividade.
///
/// <para>Os guardrails rodam DENTRO da sessao da CLI e, ate a Frente 13 (RIC-227), so
/// conseguiam avaliar O QUE estava sendo feito — nunca QUEM fazia. A atribuicao de skills no
/// cadastro ja dizia que apenas o Systems Architect cria branch, mas nada impedia outro
/// agente de rodar <c>git checkout -b</c> na mao e passar.</para>
///
/// <para>Viaja por variavel de ambiente em vez de arquivo: o <c>active-execution.json</c> e
/// unico por usuario, entao duas execucoes simultaneas se sobrescreveriam — e execucao
/// simultanea da mesma atividade ja aconteceu em 03/08.</para>
/// </summary>
/// <param name="AgentName">Nome do agente do passo (ex.: <c>SystemsArchitect</c>).</param>
/// <param name="Issue">Codigo da ISSUE em execucao.</param>
public sealed record CliExecutionRole(string? AgentName, string? Issue)
{
  /// <summary>Variavel com o agente do passo em execucao.</summary>
  public const string AgentEnvVar = "PEOPLEBUDGET_ACTIVE_AGENT";

  /// <summary>Variavel com a ISSUE em execucao.</summary>
  public const string IssueEnvVar = "PEOPLEBUDGET_ACTIVE_ISSUE";
  public const string ExecutionEnvVar = "PEOPLEBUDGET_ACTIVE_EXECUTION_ID";

  /// <summary>Pares prontos para o ambiente do processo filho. Campo vazio nao entra — uma
  /// variavel presente porem em branco faria o guard tratar como "sem agente" de um jeito
  /// diferente de "variavel ausente".</summary>
  public IEnumerable<KeyValuePair<string, string>> ToEnvironment()
  {
    if (!string.IsNullOrWhiteSpace(AgentName))
      yield return new KeyValuePair<string, string>(AgentEnvVar, AgentName.Trim());

    if (!string.IsNullOrWhiteSpace(Issue))
      yield return new KeyValuePair<string, string>(IssueEnvVar, Issue.Trim());
  }
}

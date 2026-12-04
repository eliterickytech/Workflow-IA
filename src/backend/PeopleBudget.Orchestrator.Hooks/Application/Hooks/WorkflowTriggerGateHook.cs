using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// Gate do AGENTS.md §5.0 por software (RIC-53 / H1), em DOIS eventos e duas naturezas.
///
/// <para><c>UserPromptSubmit</c> — dispara quando o prompt indica inicio de atividade
/// (chave de ISSUE, ex.: DRHOPERACAO-558, ou verbo de inicio proximo de um objeto de
/// trabalho) e nao ha execucao ativa. Injeta contexto mandando perguntar a ISSUE e assumi-la
/// pela sessao do harness (workflow Harness, sem escolha de workflow) ANTES de qualquer acao.</para>
///
/// <para><c>PreToolUse</c> — BLOQUEIA a primeira acao que muda alguma coisa (escrever
/// arquivo, mexer no git) enquanto nao houver execucao registrada. Existe porque
/// <c>UserPromptSubmit</c> so existe no Claude: nas outras tres CLIs o gate nao dispararia
/// nunca, e um gate que nao dispara nao protege nada. Alem disso, contexto injetado e
/// sugestao — o agente pode seguir sem ela; <c>exit 2</c> ele nao tem como ignorar.</para>
///
/// <para>Nao consulta a API: a sessao do harness nao escolhe workflow, entao o catalogo que o gate
/// listava deixou de ser pergunta. O MAF com workflow do catalogo fica no Portal.</para>
///
/// <para>O bloqueio de <c>PreToolUse</c> NAO se aplica quando o projeto ativo e o proprio
/// orquestrador (RIC-254): e o modo <c>Workflow</c>, que o AGENTS.md secao 5.0 manda rodar
/// sem gate. O gate de <c>UserPromptSubmit</c> segue disparando — la o custo de um contexto
/// a mais e zero, e o texto ja instrui a ignora-lo nesse modo.</para>
/// </summary>
public sealed partial class WorkflowTriggerGateHook(
  IExecutionState state,
  IMessageTemplates templates,
  IWorkspace? workspace = null,
  Func<string, string?>? readEnvironment = null) : IHook
{
  /// <summary>Declara trabalho fora de workflow (manutencao, exploracao). Vale so para o
  /// bloqueio de PreToolUse — o modo ad-hoc e legitimo, mas precisa ser escolha declarada,
  /// nao o caminho de menor resistencia.</summary>
  public const string AdHocEnvVar = "PEOPLEBUDGET_ADHOC";

  public string Name => "workflow_trigger_gate";

  public HookDecision Execute(HookPayload payload)
  {
    if (state.HasActiveExecution)
      return HookDecision.Allow();

    return payload.Prompt is { Length: > 0 } prompt
      ? EvaluatePrompt(prompt.ToLowerInvariant())
      : EvaluateTool(payload);
  }

  /// <summary>UserPromptSubmit: intencao de atividade no texto -> injeta o gate.</summary>
  private HookDecision EvaluatePrompt(string prompt)
  {
    if (!MatchesTrigger(prompt))
      return HookDecision.Allow();

    return HookDecision.Context(templates.Load(Name, "context-gate"), eventName: "UserPromptSubmit");
  }

  /// <summary>
  /// PreToolUse: acao que MUDA alguma coisa sem execucao registrada -> bloqueia.
  /// A saida ad-hoc e por variavel de ambiente e nao vale para o gate de prompt: la o
  /// custo de um contexto a mais e zero, aqui o custo de um bloqueio indevido e a sessao.
  /// </summary>
  private HookDecision EvaluateTool(HookPayload payload)
  {
    if (ActivityRegistrationRule.IsOrchestratorMaintenance(workspace?.Slug))
      return HookDecision.Allow();

    var action = ActivityRegistrationRule.ActionRequiringRegistration(
      payload.ToolName, payload.FilePath, payload.Command);

    if (action is null || IsAdHocSession())
      return HookDecision.Allow();

    return ActivityRegistrationRule.Block(action, templates.Load(Name, "block-unregistered"));
  }

  /// <summary>
  /// Sessao declarada ad-hoc por env (1/true/yes, sem diferenciar caixa).
  ///
  /// <para>A leitura do ambiente e injetavel porque o ambiente do processo e GLOBAL: em
  /// 23/09/2026 a suite do Hooks falhou tres testes de bloqueio numa maquina aberta em
  /// modo ad-hoc — o teste herdava a variavel do terminal e o gate liberava. O caminho
  /// inverso tambem existia: o teste que ligava a variavel com
  /// <c>Environment.SetEnvironmentVariable</c> a deixava visivel para as outras classes que
  /// o xUnit roda em paralelo. Em producao o default continua sendo o ambiente real.</para>
  /// </summary>
  private bool IsAdHocSession()
  {
    var value = (readEnvironment ?? Environment.GetEnvironmentVariable)(AdHocEnvVar);
    return value is not null
      && (value.Equals("1", StringComparison.OrdinalIgnoreCase)
        || value.Equals("true", StringComparison.OrdinalIgnoreCase)
        || value.Equals("yes", StringComparison.OrdinalIgnoreCase));
  }

  private static bool MatchesTrigger(string prompt)
    => IssueKeyRegex().IsMatch(prompt)
    || ActivityIntentRegex().IsMatch(prompt);

  /// <summary>Chave de ISSUE em prompt lowercased (drhoperacao-558, ric-99),
  /// excluindo tokens tecnicos comuns que casariam o padrao (utf-8, sha-256...).</summary>
  [GeneratedRegex(@"\b(?!utf-|sha-|iso-|rfc-|md-|x-)[a-z][a-z0-9]{1,}-\d+\b")]
  private static partial Regex IssueKeyRegex();

  /// <summary>Verbo de inicio de trabalho a ate 50 chars de um objeto de
  /// trabalho (atividade/issue/demanda/...), em prompt lowercased.</summary>
  [GeneratedRegex(@"\b(iniciar|come[cç]ar|desenvolver|implementar|trabalhar|atuar|resolver|corrigir|retomar|continuar)\b.{0,50}\b(atividade|issue|demanda|tarefa|hist[oó]ria|historia|hotfix|bug|workflow)\b")]
  private static partial Regex ActivityIntentRegex();
}

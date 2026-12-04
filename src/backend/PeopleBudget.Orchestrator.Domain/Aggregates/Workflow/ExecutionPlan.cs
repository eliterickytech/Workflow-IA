using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Step planejado do workflow, fotografado na execucao no registro (snapshot do
/// `workflows.steps[]`). Da o esqueleto da timeline antes de existir qualquer
/// stepRun. <see cref="Order"/> ja vem normalizada para decimal (35 -> 3.5) para
/// casar com o <see cref="ExecutionStepRun.StepOrder"/> dos runs.
/// </summary>
public class ExecutionPlannedStep
{
  /// <summary>Id do step (WorkflowStepId.Value). Casa com o
  /// <see cref="ExecutionLoopIteration.FromStepId"/>/<c>ToStepId</c>, permitindo
  /// desenhar o grafo executado e destacar as arestas percorridas.</summary>
  public Guid StepId { get; set; }

  /// <summary>Ordem do step, inteira e consecutiva, copiada do cadastro.</summary>
  public int Order { get; set; }

  /// <summary>Nome canonico do agente (PascalCase) do step.</summary>
  public string AgentName { get; set; } = string.Empty;

  /// <summary>Se true, a UI exibe os botoes Aprovar/Ajustar/Cancelar no card.</summary>
  public bool RequiresApproval { get; set; }

  /// <summary>Tipo do step (Normal, GroupChat, ConditionalRoute, Join) para a UI
  /// renderizar variacoes.</summary>
  public string? StepType { get; set; }

  /// <summary>Campo de roteamento do step de condicao (design-time).</summary>
  public string? ConditionalField { get; set; }

  /// <summary>Aresta de falha tecnica (WorkflowStepId.Value). Null = terminal.</summary>
  public Guid? NextStepIdOnFailure { get; set; }

  /// <summary>Politica do step Join (AllOf/AnyOf). Null nos demais tipos.</summary>
  public string? JoinPolicy { get; set; }

  /// <summary>Rotas n-arias de saida fotografadas do workflow — a topologia que
  /// a tela precisa para desenhar as arestas condicionais.</summary>
  public List<ExecutionPlannedRoute> Routes { get; set; } = new();
}

/// <summary>Rota de saida fotografada no snapshot do plano (espelho de
/// <see cref="WorkflowStepRoute"/>). Mutavel por exigencia do driver Mongo.</summary>

/// <summary>Rota de saida fotografada no snapshot do plano (espelho de
/// <see cref="WorkflowStepRoute"/>). Mutavel por exigencia do driver Mongo.</summary>
public class ExecutionPlannedRoute
{
  public string? Field { get; set; }
  public string Operator { get; set; } = string.Empty;
  public string? Value { get; set; }
  public Guid TargetStepId { get; set; }
  public bool IsDefault { get; set; }
  public string? Verdict { get; set; }
  public int MaxIterations { get; set; }
}

/// <param name="ArtifactsPath">
/// Area de trabalho DESCARTAVEL da execucao (<c>pb-exec/{id}/artifacts</c>): rascunho, saida
/// intermediaria, o que so interessa enquanto a execucao roda.
/// </param>
/// <param name="DeliverablesPath">
/// Onde vive a ENTREGA da atividade: <c>data/{slug}/out/{ISSUE}</c> (RIC-227, Frente 14).
///
/// <para>Ate aqui os dois eram a mesma pasta, e a entrega ia junto com o rascunho para um
/// diretorio efemero por execucao. Na pratica isso significava que contexto de negocio, SDD,
/// ADRs e ata de cada rodada caiam num canto diferente — duas execucoes da mesma issue nao se
/// encontravam, e nada disso ficava versionado. O caminho estavel por ISSUE ja era a convencao
/// do projeto (AGENTS.md e skills), so que nenhuma linha do runtime a conhecia: por isso o
/// harness gravava certo e o Modelo A gravava em <c>C:\pb-exec</c>, um default que ninguem
/// escolheu.</para>
/// </param>
/// <param name="KnowledgeBasePath">
/// Raiz da base de conhecimento — o repo cadastrado como subprojeto <c>AI</c>, de onde saem
/// <c>.ai/_shared/skills</c>, <c>.ai/{slug}/stack</c> e os guardrails (RIC-227).
///
/// <para>Sem este endereco no envelope o agente DEDUZ a base a partir do repositorio onde
/// esta pisando. Medido em 05/08: o Product Owner comecou procurando
/// <c>hr-peoplebudget-management\.ai\_shared\skills</c>, que nao existe, e gastou nove chamadas
/// de ferramenta — glob sem resultado, leitura negada, listagem da raiz — ate achar o hub por
/// tentativa e erro. O caminho ja estava cadastrado o tempo todo.</para>
/// </param>

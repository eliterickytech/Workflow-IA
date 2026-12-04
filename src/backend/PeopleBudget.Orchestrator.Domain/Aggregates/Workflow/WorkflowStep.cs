using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public class WorkflowStep : Entity<WorkflowStepId>
{
  public WorkflowId WorkflowId { get; private set; }
  public AgentId AgentId { get; private set; }

  /// <summary>Nome do agente denormalizado (PascalCase: "ProductOwner",
  /// "SystemsArchitect", "RoundtableFacilitator"). Evita lookup na collection
  /// `agents` so para mostrar o nome na UI.</summary>
  public string AgentName { get; private set; } = string.Empty;

  public int Order { get; private set; }
  public bool RequiresApproval { get; private set; }
  public int TimeoutMinutes { get; private set; }

  public EStepType StepType { get; private set; }

  public string? OutputArtifactPath { get; private set; }

  public string? ConditionalField { get; private set; }

  public WorkflowStepId? NextStepIdOnSuccess { get; private set; }
  public WorkflowStepId? NextStepIdOnFailure { get; private set; }
  public int MaxRetries { get; private set; }

  private List<WorkflowStepRoute> _routes = new();

  /// <summary>
  /// Arestas condicionais de saida, avaliadas sobre os campos estruturados que
  /// o step emitiu. Substituem apenas o lado do SUCESSO — a aresta de falha
  /// tecnica continua em <see cref="NextStepIdOnFailure"/>.
  ///
  /// Precedencia: havendo rotas, elas decidem e
  /// <see cref="NextStepIdOnSuccess"/> e ignorado; sem rotas, vale
  /// <see cref="NextStepIdOnSuccess"/> e, na ausencia dele, o proximo step por
  /// ordem. E o que mantem os workflows antigos executando sem migracao.
  /// </summary>
  public IReadOnlyCollection<WorkflowStepRoute> Routes => _routes.AsReadOnly();

  /// <summary>Politica de convergencia quando <see cref="StepType"/> e
  /// <see cref="EStepType.Join"/>. Null nos demais tipos.</summary>
  public EJoinPolicy? JoinPolicy { get; private set; }

  internal WorkflowStep(
    WorkflowStepId id,
    WorkflowId workflowId,
    AgentId agentId,
    string agentName,
    int order,
    bool requiresApproval,
    int timeoutMinutes,
    EStepType stepType = EStepType.Normal,
    string? outputArtifactPath = null,
    string? conditionalField = null,
    WorkflowStepId? nextStepIdOnSuccess = null,
    WorkflowStepId? nextStepIdOnFailure = null,
    int maxRetries = 0)
  {
    Id = id;
    WorkflowId = workflowId;
    AgentId = agentId;
    AgentName = agentName ?? string.Empty;
    Order = order;
    RequiresApproval = requiresApproval;
    TimeoutMinutes = timeoutMinutes;
    StepType = stepType;
    OutputArtifactPath = outputArtifactPath;
    ConditionalField = conditionalField;
    NextStepIdOnSuccess = nextStepIdOnSuccess;
    NextStepIdOnFailure = nextStepIdOnFailure;
    MaxRetries = maxRetries;
  }

  internal void SetTransitions(WorkflowStepId? onSuccess, WorkflowStepId? onFailure)
  {
    NextStepIdOnSuccess = onSuccess;
    NextStepIdOnFailure = onFailure;
  }

  /// <summary>Substitui as rotas condicionais. Entra por metodo, e nao pelo
  /// construtor, porque a assinatura do construtor e localizada por reflection
  /// nos testes e um parametro novo invalidaria dezenas de chamadas.</summary>
  internal void SetRoutes(IEnumerable<WorkflowStepRoute>? routes)
    => _routes = routes?.ToList() ?? new List<WorkflowStepRoute>();

  /// <summary>Define a politica de convergencia. Entra por metodo, e nao pelo
  /// construtor, pela mesma razao de <see cref="SetRoutes"/>: o construtor e
  /// localizado por reflection nos testes.</summary>
  internal void SetJoinPolicy(EJoinPolicy? policy) => JoinPolicy = policy;

  private WorkflowStep() { }
}

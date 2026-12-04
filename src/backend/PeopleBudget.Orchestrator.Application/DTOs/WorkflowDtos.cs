using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.DTOs;

public record WorkflowDto(
  string Id,
  string Name,
  string Description,
  EWorkflowType Type,
  EWorkflowContext Context,
  /// <summary>Derivado: true se algum step exige aprovacao.</summary>
  bool RequiresApproval,
  bool UseRAG,
  bool EnableCheckpoints,
  bool IsActive,
  string Version,
  DateTime CreatedAt,
  string CreatedBy,
  List<WorkflowStepDto> Steps,
  /// <summary>Fan-out concorrente (RIC-129): teto de CLIs por execucao 1 (false) vs N (true).</summary>
  bool ParallelFanOut = false,
  /// <summary>Catalogo (RIC-110): title/use_when/phases que migraram do config.json.</summary>
  string? CatalogTitle = null,
  string? CatalogUseWhen = null,
  List<string>? CatalogPhases = null,
  /// <summary>Identificador estavel do catalogo (RIC-254): basic/middle/sdd-simple. E por
  /// ele que hooks e skills resolvem o workflow — <see cref="Name"/> e exibicao e o Portal
  /// permite renomear.</summary>
  string? CatalogKey = null);

public record WorkflowStepDto(
  string Id,
  string AgentId,
  string AgentName,
  int Order,
  bool RequiresApproval,
  int TimeoutMinutes,
  string? StepType = null,
  string? ConditionalField = null,
  string? NextStepIdOnSuccess = null,
  string? NextStepIdOnFailure = null,
  int MaxRetries = 0,
  string? OutputArtifactPath = null,
  List<WorkflowStepRouteDto>? Routes = null,
  string? JoinPolicy = null);

/// <summary>Aresta condicional de saida de um step. Substitui apenas o lado do
/// SUCESSO — a aresta de falha tecnica continua em `NextStepIdOnFailure`.
/// `Operator` = Equals | NotEquals | Contains | NotContains | Exists | NotExists.
/// `IsDefault` marca a rota "else", no maximo uma por step.</summary>
public record WorkflowStepRouteDto(
  string? Field,
  string Operator,
  string? Value,
  string TargetStepId,
  bool IsDefault = false,
  string? Verdict = null,
  int MaxIterations = 0);

public record CreateWorkflowRequest(
  string Name,
  string Description,
  EWorkflowType Type,
  EWorkflowContext Context,
  bool UseRAG,
  bool EnableCheckpoints,
  List<CreateWorkflowStepRequest>? Steps,
  bool ParallelFanOut = false);

public record CreateWorkflowStepRequest(
  string AgentId,
  string? AgentName,
  int Order,
  bool RequiresApproval,
  int TimeoutMinutes,
  string? StepType = null,
  string? ConditionalField = null,
  int MaxRetries = 0,
  string? OutputArtifactPath = null);

public record UpdateWorkflowRequest(
  string Name,
  string Description,
  bool UseRAG,
  bool EnableCheckpoints,
  bool ParallelFanOut = false);

/// <summary>Payload do save-graph (PUT /api/workflows/{id}/graph): substitui
/// TODO o grafo (steps + arestas) de uma vez. So o grafo — metadados
/// (nome/descricao/RAG/checkpoints) vao pelo PUT /api/workflows/{id}.</summary>
public record SaveWorkflowGraphRequest(
  List<GraphStepRequest> Steps);

/// <summary>Um step do grafo vindo do builder. `Id` e o WorkflowStepId (CSUUID)
/// gerado pelo CLIENTE, para as arestas referenciarem ids reais no mesmo payload.
/// `StepType` = Normal | GroupChat | ConditionalRoute.</summary>
public record GraphStepRequest(
  string Id,
  string AgentId,
  string? AgentName,
  int Order,
  string? StepType,
  bool RequiresApproval,
  int TimeoutMinutes,
  int MaxRetries,
  string? ConditionalField,
  string? OutputArtifactPath,
  string? NextStepIdOnSuccess,
  string? NextStepIdOnFailure,
  List<WorkflowStepRouteDto>? Routes = null,
  string? JoinPolicy = null);

namespace PeopleBudget.Orchestrator.Application.DTOs;

public record AgentDto(
  string Id,
  string Name,
  string DisplayName,
  string Description,
  bool IsActive,
  string Version,
  DateTime CreatedAt,
  string CreatedBy,
  List<AgentInstructionDto> Instructions,
  List<AgentSkillDto> Skills,
  List<string> SubAgentIds,
  List<AgentToolDto>? Tools = null,
  List<AgentOutputDto>? Outputs = null,
  List<string>? KnowledgeScopes = null,
  string? ProjectId = null,
  List<AgentFieldSpecDto>? Fields = null);

public record AgentOutputDto(
  string Name,
  string Type,
  bool Required,
  string Description,
  /// <summary>Variantes de workflow (basic/middle/sdd_simple) em que este output e
  /// produzido (RIC-101). Vazio/ausente = vale para todas.</summary>
  List<string>? WorkflowVariants = null);

/// <summary>Campo estruturado que o agente emite junto da saida textual, lido
/// pelo roteamento por condicao. Distinto de <see cref="AgentOutputDto"/>, que
/// declara arquivos. <c>Type</c> aceita <c>Text</c> ou <c>List</c>.</summary>
public record AgentFieldSpecDto(
  string Name,
  string Type,
  bool Required,
  List<string> AllowedValues,
  string Description,
  PeopleBudget.Orchestrator.Domain.Aggregates.Agent.AgentFieldEmptyCondition? EmptyAllowedWhen = null);

public record AgentInstructionDto(
  string Id,
  string Category,
  string Content,
  int Order,
  string? ProjectId = null);

public record AgentSkillDto(
  string Id,
  string SkillId,
  bool IsActive,
  DateTime CreatedAt,
  DateTime? UpdatedAt,
  string? ProjectId = null);

public record AgentToolDto(
  string Id,
  string ToolId,
  bool IsActive,
  DateTime CreatedAt,
  DateTime? UpdatedAt,
  string? ProjectId = null);

public record AssignToolToAgentRequest(
  string ToolId,
  string? ProjectId = null);

public record CreateAgentRequest(
  string Name,
  string Description,
  string? DisplayName = null);

public record UpdateAgentRequest(
  string Name,
  string Description,
  string? DisplayName = null);

public record AddInstructionRequest(
  string Category,
  string Content,
  int Order,
  string? ProjectId = null);

public record AssignSkillRequest(
  string SkillId,
  string? ProjectId = null);

public record ReplaceAgentOutputsRequest(
  List<AgentOutputDto> Outputs);

public record ReplaceAgentKnowledgeScopesRequest(
  List<string> KnowledgeScopes);

public record ReplaceAgentFieldsRequest(
  List<AgentFieldSpecDto> Fields);

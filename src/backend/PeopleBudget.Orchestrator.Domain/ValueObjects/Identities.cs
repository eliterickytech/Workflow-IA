using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

public record AgentId(Guid Value)
{
  public static AgentId CreateNew() => new(Guid.NewGuid());
  public static AgentId FromString(string value) => new(Guid.Parse(value));
}

public record WorkflowId(Guid Value)
{
  public static WorkflowId CreateNew() => new(Guid.NewGuid());
  public static WorkflowId FromString(string value) => new(Guid.Parse(value));
}

public record UserId(Guid Value)
{
  public static UserId CreateNew() => new(Guid.NewGuid());
  public static UserId FromString(string value) => new(Guid.Parse(value));
}

public record SquadId(Guid Value)
{
  public static SquadId CreateNew() => new(Guid.NewGuid());
  public static SquadId FromString(string value) => new(Guid.Parse(value));
}

public record AgentToolId(Guid Value)
{
  public static AgentToolId CreateNew() => new(Guid.NewGuid());
  public static AgentToolId FromString(string value) => new(Guid.Parse(value));
}

public record UserProjectWorkspaceId(Guid Value)
{
  public static UserProjectWorkspaceId CreateNew() => new(Guid.NewGuid());
  public static UserProjectWorkspaceId FromString(string value) => new(Guid.Parse(value));
}

public record AuditLogId(Guid Value)
{
  public static AuditLogId CreateNew() => new(Guid.NewGuid());
  public static AuditLogId FromString(string value) => new(Guid.Parse(value));
}

public record ActivityId(Guid Value)
{
  public static ActivityId CreateNew() => new(Guid.NewGuid());
  public static ActivityId FromString(string value) => new(Guid.Parse(value));
}

public record SkillId(Guid Value)
{
  public static SkillId CreateNew() => new(Guid.NewGuid());
  public static SkillId FromString(string value) => new(Guid.Parse(value));
}

public record MemoryId(Guid Value)
{
  public static MemoryId CreateNew() => new(Guid.NewGuid());
  public static MemoryId FromString(string value) => new(Guid.Parse(value));
}

public record AgentInstructionId(Guid Value)
{
  public static AgentInstructionId CreateNew() => new(Guid.NewGuid());
  public static AgentInstructionId FromString(string value) => new(Guid.Parse(value));
}

public record AgentSkillId(Guid Value)
{
  public static AgentSkillId CreateNew() => new(Guid.NewGuid());
  public static AgentSkillId FromString(string value) => new(Guid.Parse(value));
}

public record AiProviderId(Guid Value)
{
  public static AiProviderId CreateNew() => new(Guid.NewGuid());
  public static AiProviderId FromString(string value) => new(Guid.Parse(value));
}

public record PrerequisiteId(Guid Value)
{
  public static PrerequisiteId CreateNew() => new(Guid.NewGuid());
  public static PrerequisiteId FromString(string value) => new(Guid.Parse(value));
}

public record AiModelId(Guid Value)
{
  public static AiModelId CreateNew() => new(Guid.NewGuid());
}

public record McpServerId(Guid Value)
{
  public static McpServerId CreateNew() => new(Guid.NewGuid());
  public static McpServerId FromString(string value) => new(Guid.Parse(value));
}

public record PromptTemplateId(Guid Value)
{
  public static PromptTemplateId CreateNew() => new(Guid.NewGuid());
  public static PromptTemplateId FromString(string value) => new(Guid.Parse(value));
}

/// <summary>Identidade da FORMA do prompt de agente (RIC-213).</summary>
public record PromptFormId(Guid Value)
{
  public static PromptFormId CreateNew() => new(Guid.NewGuid());
  public static PromptFormId FromString(string value) => new(Guid.Parse(value));
}

/// <summary>Identidade do bloco de instrucao compartilhado entre agentes (RIC-213).</summary>
public record SharedInstructionId(Guid Value)
{
  public static SharedInstructionId CreateNew() => new(Guid.NewGuid());
  public static SharedInstructionId FromString(string value) => new(Guid.Parse(value));
}

public record McpToolId(Guid Value)
{
  public static McpToolId CreateNew() => new(Guid.NewGuid());
  public static McpToolId FromString(string value) => new(Guid.Parse(value));
}

/// <summary>Id do catalogo standalone de tools (colecao `tools`). Referenciado
/// por agents.tools[].toolId.</summary>
public record ToolId(Guid Value)
{
  public static ToolId CreateNew() => new(Guid.NewGuid());
  public static ToolId FromString(string value) => new(Guid.Parse(value));
}

public record WorkflowStepId(Guid Value)
{
  public static WorkflowStepId CreateNew() => new(Guid.NewGuid());
}

public record ProjectId(Guid Value)
{
  public static ProjectId CreateNew() => new(Guid.NewGuid());
  public static ProjectId FromString(string value) => new(Guid.Parse(value));
}

public record SubProjectId(Guid Value)
{
  public static SubProjectId CreateNew() => new(Guid.NewGuid());
  public static SubProjectId FromString(string value) => new(Guid.Parse(value));
}

public record TechnologyId(Guid Value)
{
  public static TechnologyId CreateNew() => new(Guid.NewGuid());
  public static TechnologyId FromString(string value) => new(Guid.Parse(value));
}

public record RoleId(Guid Value)
{
  public static RoleId CreateNew() => new(Guid.NewGuid());
  public static RoleId FromString(string value) => new(Guid.Parse(value));
}

public record SubProjectInstructionId(Guid Value)
{
  public static SubProjectInstructionId CreateNew() => new(Guid.NewGuid());
}

public record SubProjectDiagramId(Guid Value)
{
  public static SubProjectDiagramId CreateNew() => new(Guid.NewGuid());
}

public record DomainId(Guid Value)
{
  public static DomainId CreateNew() => new(Guid.NewGuid());
  public static DomainId FromString(string value) => new(Guid.Parse(value));
}

public record DomainUrlId(Guid Value)
{
  public static DomainUrlId CreateNew() => new(Guid.NewGuid());
  public static DomainUrlId FromString(string value) => new(Guid.Parse(value));
}

public record NotificationId(Guid Value)
{
  public static NotificationId CreateNew() => new(Guid.NewGuid());
  public static NotificationId FromString(string value) => new(Guid.Parse(value));
}

public record KnowledgeQaMessageId(Guid Value)
{
  public static KnowledgeQaMessageId CreateNew() => new(Guid.NewGuid());
  public static KnowledgeQaMessageId FromString(string value) => new(Guid.Parse(value));
}

public record AccessRequestId(Guid Value)
{
  public static AccessRequestId CreateNew() => new(Guid.NewGuid());
  public static AccessRequestId FromString(string value) => new(Guid.Parse(value));
}

public record CatalogFamilyId(Guid Value)
{
  public static CatalogFamilyId CreateNew() => new(Guid.NewGuid());
  public static CatalogFamilyId FromString(string value) => new(Guid.Parse(value));
}

public record CatalogFileId(Guid Value)
{
  public static CatalogFileId CreateNew() => new(Guid.NewGuid());
  public static CatalogFileId FromString(string value) => new(Guid.Parse(value));
}

public record BootstrapDocumentId(Guid Value)
{
  public static BootstrapDocumentId CreateNew() => new(Guid.NewGuid());
  public static BootstrapDocumentId FromString(string value) => new(Guid.Parse(value));
}

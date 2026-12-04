using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class AgentMappings
{
  public static AgentDto ToDto(this Agent agent) => new(
    agent.Id.Value.ToString(),
    agent.Name,
    agent.DisplayName,
    agent.Description,
    agent.IsActive,
    agent.Version.ToString(),
    agent.CreatedAt,
    agent.CreatedBy.ToString(),
    agent.Instructions.Select(i => i.ToDto()).OrderBy(i => i.Order).ToList(),
    agent.Skills.Select(s => s.ToDto()).ToList(),
    agent.SubAgentIds.Select(id => id.Value.ToString()).ToList(),
    agent.Tools.Select(t => t.ToDto()).ToList(),
    agent.Outputs.Select(o => o.ToDto()).ToList(),
    agent.KnowledgeScopes.ToList(),
    agent.ProjectId?.ToString(),
    agent.Fields.Select(f => f.ToDto()).ToList());

  /// <summary>Projecao para resposta HTTP (RIC-97): blocos de OUTROS projetos
  /// nao saem do backend. Mantem blocos compartilhados (ProjectId == null) e os
  /// blocos dos projetos permitidos pelo escopo; Administrador Global
  /// (AllProjects) enxerga tudo com o projectId por bloco.</summary>
  public static AgentDto ToDto(this Agent agent, ProjectScope scope)
  {
    var dto = agent.ToDto();
    if (scope.AllProjects)
      return dto;

    bool Visible(string? blockProjectId) =>
      blockProjectId is null
      || (Guid.TryParse(blockProjectId, out var pid) && scope.Allows(pid));

    return dto with
    {
      Instructions = dto.Instructions.Where(i => Visible(i.ProjectId)).ToList(),
      Skills = dto.Skills.Where(s => Visible(s.ProjectId)).ToList(),
      Tools = dto.Tools?.Where(t => Visible(t.ProjectId)).ToList()
    };
  }

  public static AgentOutputDto ToDto(this AgentOutput output) => new(
    output.Name,
    output.Type,
    output.Required,
    output.Description,
    output.WorkflowVariants.Count > 0 ? output.WorkflowVariants.ToList() : null);

  public static AgentFieldSpecDto ToDto(this AgentFieldSpec field) => new(
    field.Name,
    field.Type.ToString(),
    field.Required,
    field.AllowedValues.ToList(),
    field.Description,
    field.EmptyAllowedWhen);

  public static AgentInstructionDto ToDto(this AgentInstruction instruction) => new(
    instruction.Id.Value.ToString(),
    instruction.Category,
    instruction.Content,
    instruction.Order,
    instruction.ProjectId?.ToString());

  public static AgentSkillDto ToDto(this AgentSkill skill) => new(
    skill.Id.Value.ToString(),
    skill.SkillId.Value.ToString(),
    skill.IsActive,
    skill.CreatedAt,
    skill.UpdatedAt,
    skill.ProjectId?.ToString());

  public static AgentToolDto ToDto(this AgentTool tool) => new(
    tool.Id.Value.ToString(),
    tool.ToolId.Value.ToString(),
    tool.IsActive,
    tool.CreatedAt,
    tool.UpdatedAt,
    tool.ProjectId?.ToString());
}

public static class SkillMappings
{
  public static SkillDto ToDto(this Skill skill) => new(
    skill.Id.Value.ToString(),
    skill.Name,
    skill.DisplayName,
    skill.Description,
    skill.Category,
    skill.Content,
    skill.IsActive,
    skill.CreatedAt,
    skill.CreatedBy.ToString(),
    skill.UpdatedAt,
    skill.Parameters.Select(p => p.ToDto()).ToList())
  {
    ProjectId = skill.ProjectId,
    Requires = skill.Requires.ToList(),
    Attachments = skill.Attachments.Select(a => new SkillAttachmentDto(a.Path, a.Content)).ToList()
  };

  public static SkillParameterDto ToDto(this SkillParameter param) => new(
    param.Name,
    param.Type,
    param.Required,
    param.DefaultValue,
    param.Description);
}

public static class WorkflowMappings
{
  public static WorkflowDto ToDto(this Workflow workflow) => new(
    workflow.Id.Value.ToString(),
    workflow.Name,
    workflow.Description,
    workflow.Type,
    workflow.Context,
    workflow.RequiresApproval,
    workflow.UseRAG,
    workflow.EnableCheckpoints,
    workflow.IsActive,
    workflow.Version.ToString(),
    workflow.CreatedAt,
    workflow.CreatedBy.ToString(),
    workflow.Steps.Select(s => s.ToDto()).OrderBy(s => s.Order).ToList(),
    workflow.ParallelFanOut,
    workflow.CatalogTitle,
    workflow.CatalogUseWhen,
    workflow.CatalogPhases.ToList(),
    workflow.CatalogKey);

  public static WorkflowStepDto ToDto(this WorkflowStep step) => new(
    step.Id.Value.ToString(),
    step.AgentId.Value.ToString(),
    step.AgentName,
    step.Order,
    step.RequiresApproval,
    step.TimeoutMinutes,
    step.StepType.ToString(),
    step.ConditionalField,
    step.NextStepIdOnSuccess?.Value.ToString(),
    step.NextStepIdOnFailure?.Value.ToString(),
    step.MaxRetries,
    step.OutputArtifactPath,
    step.Routes.Select(route => route.ToDto()).ToList(),
    step.JoinPolicy?.ToString());

  public static WorkflowStepRouteDto ToDto(this WorkflowStepRoute route) => new(
    route.Field,
    route.Operator.ToString(),
    route.Value,
    route.TargetStepId.Value.ToString(),
    route.IsDefault,
    route.Verdict?.ToString(),
    route.MaxIterations);
}

public static class ProjectMappings
{
  public static ProjectDto ToDto(this Project project) => new(
    project.Id.Value.ToString(),
    project.Name,
    project.Slug,
    project.Description,
    project.IsActive,
    project.CreatedAt,
    project.CreatedBy.ToString(),
    project.Tracker?.ToString(),
    project.Repository?.ToString());
}

public static class SubProjectMappings
{
  public static SubProjectDto ToDto(this SubProject subProject) => new(
    subProject.Id.Value.ToString(),
    subProject.Name,
    subProject.DisplayName,
    subProject.Description,
    subProject.ProjectId?.Value.ToString() ?? string.Empty,
    subProject.TechnologyId?.Value.ToString(),
    subProject.RepoPath,
    subProject.IsActive,
    subProject.CreatedAt,
    subProject.CreatedBy.ToString(),
    subProject.Instructions.Select(i => i.ToDto()).OrderBy(i => i.Order).ToList(),
    subProject.Diagrams.Select(d => d.ToDto()).ToList(),
    subProject.StackKey,
    subProject.IsDefault);

  public static SubProjectInstructionDto ToDto(this SubProjectInstruction instruction) => new(
    instruction.Id.Value.ToString(),
    instruction.Category,
    instruction.Title,
    instruction.Content,
    instruction.Order);

  public static SubProjectDiagramDto ToDto(this SubProjectDiagram diagram) => new(
    diagram.Id.Value.ToString(),
    diagram.Name,
    diagram.Content,
    diagram.Format);
}

public static class UserMappings
{
  /// <summary>True quando alguma role do usuario (em qualquer projeto) resolve para o
  /// perfil Administrador Global. Desde a RIC-107 a resolucao e
  /// <see cref="ProfileResolver.ProfileOf"/>: o campo <c>Role.Profile</c> associado na
  /// tela Funcoes vence, com fallback no <c>Role.Code</c> estavel (seed M126 +
  /// backfill M163/M172) e no <c>Slugify(Name)</c> para role sem code — a mesma regra
  /// do login que emite a claim <c>globalAdmin</c>.</summary>
  public static bool ComputeIsGlobalAdmin(
    this Domain.Aggregates.User.User user,
    IReadOnlyDictionary<Guid, RoleAggregate> roleMap)
    => user.Projects.Any(m => m.RoleIds.Any(id =>
      roleMap.TryGetValue(id.Value, out var r) &&
      ProfileResolver.ProfileOf(r) == ERbacProfile.GlobalAdministrator));

  public static List<UserRoleRefDto> RoleRefs(this UserProjectMembership m, IReadOnlyDictionary<Guid, RoleAggregate> roles)
    => m.RoleIds.Select(id => roles.TryGetValue(id.Value, out var r)
        ? new UserRoleRefDto(id.Value.ToString(), r.Name, r.Code, r.Color, r.Icon,
            ProfileResolver.ProfileOf(r) is { } p ? ProfileResolver.ToCode(p) : null)
        : new UserRoleRefDto(id.Value.ToString(), id.Value.ToString(), string.Empty, null, null)).ToList();

  public static List<UserSquadRefDto> SquadRefs(this UserProjectMembership m, IReadOnlyDictionary<Guid, SquadAggregate> squads)
    => m.SquadIds.Select(id => squads.TryGetValue(id.Value, out var s)
        ? new UserSquadRefDto(id.Value.ToString(), s.Name, s.Slug)
        : new UserSquadRefDto(id.Value.ToString(), id.Value.ToString(), string.Empty)).ToList();

  /// <summary>Alem dos dados do vinculo, embute o contrato de permissoes (RIC-186):
  /// o perfil canonico e resolvido do perfil efetivo de cada role (campo Profile da
  /// tela Funcoes com fallback no code, ja computado em <see cref="RoleRefs"/>) e
  /// vira <c>IsAdministrator</c> + <c>AllowedAreas</c> no DTO — o frontend consome,
  /// nao recalcula. Sem perfil resolvido, <c>AllowedAreas</c> devolve o piso minimo
  /// (default-deny, RIC-107).</summary>
  public static UserDto ToDto(this UserProjectMembership m, Guid userId, List<UserRoleRefDto> roles, List<UserSquadRefDto> squads, bool isGlobalAdmin = false, string? defaultLlmProviderId = null)
  {
    var profile = ProfileResolver.Resolve(roles.Select(r => ProfileResolver.FromCode(r.Profile)));
    return new(
      userId.ToString(), m.Email, m.DisplayName, roles, squads, m.IsActive, m.IsPendingRelease, m.CreatedAt, m.LastLoginAt,
      NeedsConfiguration: m.Settings is null || !m.Settings.IsComplete || m.SubProjectPaths.Count == 0,
      IsGlobalAdmin: isGlobalAdmin,
      LlmProviderIds: m.LlmProviders.Select(r => r.LlmProviderId.Value.ToString()).Distinct().ToList(),
      DefaultLlmProviderId: defaultLlmProviderId,
      IsAdministrator: profile == ERbacProfile.Administrator,
      AllowedAreas: RbacAreaPolicy.AllowedAreasFor(profile),
      ProjectId: m.ProjectId.Value.ToString());
  }
}

public static class UserSettingsMappings
{
  public static UserSettingsDto ToSettingsDto(
    this UserProjectMembership m, string? defaultLlmProviderId = null)
    => new(
      m.SubProjectPaths
        .Select(p => new SubProjectPathDto(p.SubProjectId?.Value.ToString(), p.Path, p.IsActive, p.IsDefaultForAI))
        .ToList(),
      m.Settings?.Tracker?.ToDto(),
      m.Settings?.Repository?.ToDto(),
      m.LlmProviders
        .Select(r => new LlmProviderSettingDto(
          r.LlmProviderId.Value.ToString(), !string.IsNullOrEmpty(r.ApiTokenEncrypted), r.PreferredChannel))
        .ToList(),
      m.McpServers
        .Select(r => new McpServerSettingDto(
          r.McpServerId.Value.ToString(), !string.IsNullOrEmpty(r.ApiTokenEncrypted), r.TokenLast4, r.ExpiresAt))
        .ToList(),
      defaultLlmProviderId);

  public static TrackerSettingsDto ToDto(this TrackerCredentials c) => new(
    c.Provider.ToString().ToLowerInvariant(),
    c.User,
    c.Host,
    c.Organization,
    c.Project,
    PatConfigured: !string.IsNullOrEmpty(c.PatEncrypted),
    PatLast4: c.PatLast4);

  public static RepositorySettingsDto ToDto(this RepositoryCredentials c) => new(
    c.Provider.ToString().ToLowerInvariant(),
    c.User,
    c.Host,
    c.Organization,
    PatConfigured: !string.IsNullOrEmpty(c.PatEncrypted),
    PatLast4: c.PatLast4);
}

public static class AuditMappings
{
  public static AuditLogDto ToDto(this PeopleBudget.Orchestrator.Domain.Aggregates.Audit.AuditLog log) => new(
    log.Id.Value.ToString(),
    log.Action,
    log.ActorUserId,
    log.ActorEmail,
    log.TargetUserId,
    log.TargetEmail,
    log.Timestamp,
    log.Details,
    log.IpAddress,
    log.UserAgent,
    log.Channel,
    log.Category,
    log.Result,
    log.Request,
    log.Response,
    log.Prompt,
    log.Output,
    log.Error,
    log.Method,
    log.Path,
    log.RouteTemplate,
    log.QueryString,
    log.StatusCode,
    log.DurationMs,
    log.ActorRoles,
    log.TargetType,
    log.TargetId,
    log.TargetLabel,
    log.OriginExecutionId,
    log.OriginIssueKey,
    log.OriginIssueTitle);
}

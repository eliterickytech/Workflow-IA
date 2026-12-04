using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Services.Mcp;

/// <summary>
/// Coleta de contexto MCP pre-execucao, extraida do PromptBuilder (RIC-61 I4).
/// Desde o I5 a decisao de auto-invocacao vem dos metadados da skill
/// (Skill.AutoInvoke + Skill.IsReadOnly, backfill na M115) e a origem de cada
/// parametro vem de SkillParameter.Source — a inferencia por nome permanece
/// apenas como fallback para Source null, ate a UI de skills expor o campo.
/// </summary>
public class McpContextCollector : IMcpContextCollector
{
  private readonly ISkillRepository _skillRepository;
  private readonly IMCPClient _mcpClient;
  private readonly ILogger<McpContextCollector> _logger;

  public McpContextCollector(
    ISkillRepository skillRepository,
    IMCPClient mcpClient,
    ILogger<McpContextCollector> logger)
  {
    _skillRepository = skillRepository;
    _mcpClient = mcpClient;
    _logger = logger;
  }

  public async Task<CollectedMcpContext> CollectAsync(
    Agent agent,
    WorkflowStep step,
    string activity,
    string activityContext,
    List<string> projects,
    ExecutionWorkspaceInfo? workspace,
    User? user,
    CancellationToken ct = default)
  {
    var availableTools = new List<string>();
    var invocations = new List<MCPToolResult>();
    var collectedContext = new List<string>();

    foreach (var agentSkill in agent.Skills)
    {
      var skill = await _skillRepository.GetByIdAsync(agentSkill.SkillId, ct);
      if (skill is null || !skill.IsActive || string.IsNullOrWhiteSpace(skill.MCPToolName))
        continue;

      availableTools.Add($"- {skill.Name}: {skill.MCPToolName} @ {skill.MCPServerName ?? "unbound"}");

      if (!skill.AutoInvoke || !skill.IsReadOnly)
        continue;

      var parameters = InferMcpParameters(skill, activity, activityContext, projects, workspace);
      if (parameters is null)
        continue;

      try
      {
        var result = await _mcpClient.InvokeToolAsync(
          skill.Name,
          parameters,
          ct,
          new MCPInvocationContext(
            UserId: user?.Id,
            AgentName: agent.Name,
            StepOrder: step.Order,
            InvocationSource: "prompt-builder",
            AllowWrite: false));

        invocations.Add(result);

        if (result.Success && !string.IsNullOrWhiteSpace(result.Output))
        {
          collectedContext.Add($"""
            [{skill.Name}]
            {Truncate(result.Output, 1600)}
            """);
        }
      }
      catch (Exception ex)
      {
        _logger.LogWarning(ex, "MCP invocation failed while collecting prompt context for skill {SkillName}.", skill.Name);
      }
    }

    var sections = new List<string>();

    if (availableTools.Count > 0)
    {
      sections.Add($"""
        === MCP TOOLS AVAILABLE ===
        {string.Join("\n", availableTools)}
        """);
    }

    if (collectedContext.Count > 0)
    {
      sections.Add($"""
        === MCP COLLECTED CONTEXT ===
        {string.Join("\n---\n", collectedContext)}
        """);
    }

    return new CollectedMcpContext(
      string.Join("\n\n", sections.Where(section => !string.IsNullOrWhiteSpace(section))),
      invocations);
  }

  private static Dictionary<string, object>? InferMcpParameters(
    Domain.Aggregates.Skill.Skill skill,
    string activity,
    string activityContext,
    List<string> projects,
    ExecutionWorkspaceInfo? workspace)
  {
    var parameters = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

    foreach (var parameter in skill.Parameters)
    {
      var value = ResolveParameterValue(parameter, activity, activityContext, projects, workspace);

      if (value is null)
      {
        if (parameter.Required)
          return null;

        continue;
      }

      parameters[parameter.Name] = value;
    }

    return parameters;
  }

  private static object? ResolveParameterValue(
    SkillParameter parameter,
    string activity,
    string activityContext,
    List<string> projects,
    ExecutionWorkspaceInfo? workspace)
  {
    var source = parameter.Source ?? InferSourceFromParameterName(parameter.Name);

    return source switch
    {
      SkillParameterSources.Activity => activity,
      SkillParameterSources.ActivityJql => $"issuekey = \"{activity}\" OR key = \"{activity}\"",
      SkillParameterSources.ActivityContext => string.IsNullOrWhiteSpace(activityContext) ? activity : activityContext,
      SkillParameterSources.Project => projects.FirstOrDefault(),
      SkillParameterSources.WorkingBranch => workspace?.WorkingBranch ?? parameter.DefaultValue,
      SkillParameterSources.TargetBranch => parameter.DefaultValue ?? "dev",
      _ => parameter.DefaultValue
    };
  }

  /// <summary>Fallback legado para parametros sem Source (docs pre-M115 ou
  /// criados antes da UI expor o campo). Remover quando a edicao de skills
  /// cobrir os metadados de auto-invocacao.</summary>
  private static string? InferSourceFromParameterName(string parameterName)
  {
    var normalized = parameterName.Trim().ToLowerInvariant();

    return normalized switch
    {
      "issuekey" or "issue" or "activity" or "workitemid" => SkillParameterSources.Activity,
      "jql" => SkillParameterSources.ActivityJql,
      "query" or "search" or "text" or "body" or "comment" or "message" => SkillParameterSources.ActivityContext,
      "projectkey" or "project" or "repository" => SkillParameterSources.Project,
      "branch" or "sourcebranch" or "name" => SkillParameterSources.WorkingBranch,
      "targetbranch" or "basebranch" => SkillParameterSources.TargetBranch,
      "collection" => SkillParameterSources.Default,
      _ => null
    };
  }

  private static string Truncate(string value, int maxChars)
  {
    if (string.IsNullOrWhiteSpace(value) || value.Length <= maxChars)
      return value;

    return $"{value[..Math.Max(0, maxChars - 3)]}...";
  }
}

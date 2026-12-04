using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

/// <summary>
/// Tools MCP de um agente no workflow: saem das skills vinculadas a ele e passam pelo mesmo
/// corte que o gateway aplica ao harness (<see cref="McpServerApplicability"/>). Sem isso o
/// agente recebia servidor de outro projeto e tool que o tracker do projeto nao atende.
///
/// <para>Skill que aponta para servidor que nao esta cadastrado no Portal nao vira tool: o
/// motor recusaria a chamada, e anunciar ao agente uma tool que nao executa so o faz gastar
/// uma tentativa.</para>
///
/// <para>Tool atribuida direto ao agente (<c>agents.tools</c>, tela de Tools) tambem vira tool:
/// antes ela so aparecia na tela e o agente nunca a recebia. Vale para todo servidor ATIVO que a
/// anuncia habilitada e que e oferecido ao projeto.</para>
/// </summary>
public class AgentMcpToolCatalog : IAgentMcpToolCatalog
{
  private readonly ISkillRepository _skillRepository;
  private readonly IMcpServerRepository _mcpServerRepository;
  private readonly IProjectCapabilityProfileResolver _profiles;
  private readonly IToolRepository? _toolRepository;

  public AgentMcpToolCatalog(
    ISkillRepository skillRepository,
    IMcpServerRepository mcpServerRepository,
    IProjectCapabilityProfileResolver profiles,
    IToolRepository? toolRepository = null)
  {
    _toolRepository = toolRepository;
    _skillRepository = skillRepository;
    _mcpServerRepository = mcpServerRepository;
    _profiles = profiles;
  }

  public async Task<ResolvedAgentMcpToolCatalog> ResolveAsync(Agent agent, Guid? projectId, CancellationToken ct = default)
  {
    var profile = projectId is { } id
      ? await _profiles.ResolveAsync(id, ct)
      : UserCapabilityProfile.Empty;

    var tools = new List<ResolvedAgentMcpTool>();
    var serversByName = new Dictionary<string, McpServerAggregate?>(StringComparer.OrdinalIgnoreCase);

    foreach (var assignment in agent.Skills)
    {
      var skill = await _skillRepository.GetByIdAsync(assignment.SkillId, ct);
      if (skill is null || !skill.IsActive || string.IsNullOrWhiteSpace(skill.MCPToolName))
        continue;

      if (!CapabilityMatcher.IsApplicable(skill.Requires, profile))
        continue;

      var serverName = string.IsNullOrWhiteSpace(skill.MCPServerName)
        ? "default"
        : skill.MCPServerName.Trim();

      var server = await GetServerAsync(serverName, serversByName, ct);
      if (server is null
          || !McpServerApplicability.IsOfferedTo(server, projectId, profile)
          || server.IsToolDisabled(skill.MCPToolName))
        continue;

      tools.Add(new ResolvedAgentMcpTool(
        skill,
        BuildFunctionName(serverName, skill.MCPToolName),
        skill.MCPToolName.Trim(),
        serverName,
        string.IsNullOrWhiteSpace(skill.Description) ? skill.Name : skill.Description));
    }

    await AddAssignedToolsAsync(agent, projectId, profile, tools, ct);

    return new ResolvedAgentMcpToolCatalog(
      tools,
      tools.Select(tool => tool.RequestedToolName).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
      tools.Select(tool => tool.ServerName).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
      profile);
  }

  private async Task AddAssignedToolsAsync(
    Agent agent,
    Guid? projectId,
    UserCapabilityProfile profile,
    List<ResolvedAgentMcpTool> tools,
    CancellationToken ct)
  {
    var assigned = agent.Tools
      .Where(t => t.IsActive && (t.ProjectId is null || t.ProjectId == projectId))
      .ToList();
    if (_toolRepository is null || assigned.Count == 0)
      return;

    var servers = (await _mcpServerRepository.GetAllAsync(ct))
      .Where(s => s.IsActive && McpServerApplicability.IsOfferedTo(s, projectId, profile))
      .ToList();

    foreach (var assignment in assigned)
    {
      var tool = await _toolRepository.GetByIdAsync(assignment.ToolId, ct);
      if (tool is null || !tool.IsActive)
        continue;

      foreach (var server in servers.Where(s => s.Tools.Any(t =>
                 t.IsEnabled && string.Equals(t.Name, tool.Name, StringComparison.OrdinalIgnoreCase))))
      {
        var functionName = BuildFunctionName(server.Name, tool.Name);
        if (tools.Any(t => t.FunctionName == functionName))
          continue;

        tools.Add(new ResolvedAgentMcpTool(
          null,
          functionName,
          tool.Name,
          server.Name,
          string.IsNullOrWhiteSpace(tool.Content) ? tool.Name : tool.Content));
      }
    }
  }

  private async Task<McpServerAggregate?> GetServerAsync(
    string serverName,
    Dictionary<string, McpServerAggregate?> cache,
    CancellationToken ct)
  {
    if (cache.TryGetValue(serverName, out var cached))
      return cached;

    var server = await _mcpServerRepository.GetByNameAsync(serverName, ct);
    cache[serverName] = server;
    return server;
  }

  private static string BuildFunctionName(string serverName, string toolName)
  {
    var normalized = $"{serverName}_{toolName}".ToLowerInvariant();
    var chars = normalized.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray();
    return new string(chars).Trim('_');
  }
}

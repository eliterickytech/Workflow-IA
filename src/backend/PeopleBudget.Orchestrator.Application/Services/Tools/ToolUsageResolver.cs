using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Aggregates.Tool;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services.Tools;

/// <summary>
/// "Por quem e utilizado" e "de qual servidor vem" de cada tool do catalogo, tirados do cadastro.
///
/// <para>Uma tool chega ao agente por dois caminhos: atribuida direto em <c>agents.tools</c>, ou
/// por uma skill do agente. A skill leva a tool quando o vinculo MCP dela aponta para a tool
/// (<c>mCPToolName</c>) ou quando a descricao ou o conteudo a citam pelo nome, que e como as skills
/// das tools proprias do orquestrador orientam o agente. Workflow usa a tool quando algum step dele
/// roda um desses agentes.</para>
///
/// <para>Nome agregado (<c>orchestrator_db_read</c>) cobre a familia de tools com o prefixo
/// (<c>orchestrator_db_read_find</c>, <c>orchestrator_db_read_count</c>): e assim que os vinculos
/// gravados se referem as tools proprias, e o provider do agente expoe a familia inteira.</para>
/// </summary>
public static class ToolUsageResolver
{
  public const string LinkMcp = "mcp";
  public const string LinkMention = "mention";

  /// <summary>Uso de cada tool, pela chave do id da tool.</summary>
  public static IReadOnlyDictionary<ToolId, ToolUsageDto> Resolve(
    IEnumerable<Tool> tools,
    IReadOnlyCollection<Agent> agents,
    IReadOnlyCollection<Skill> skills,
    IReadOnlyCollection<Workflow> workflows)
  {
    var result = new Dictionary<ToolId, ToolUsageDto>();
    foreach (var tool in tools)
      result[tool.Id] = ResolveOne(tool, agents, skills, workflows);
    return result;
  }

  /// <summary>Servidor MCP que anuncia a tool: o nome exato primeiro; senao, o servidor com tools
  /// da familia (nome agregado). Null quando nenhum servidor cadastrado a serve.</summary>
  public static string? ResolveServerName(Tool tool, IReadOnlyCollection<McpServer> servers)
  {
    var name = tool.Name.Trim();
    var ordered = servers.OrderByDescending(s => s.IsActive).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();

    var exact = ordered.FirstOrDefault(s => s.Tools.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)));
    if (exact is not null)
      return exact.Name;

    var family = ordered.FirstOrDefault(s => s.Tools.Any(t => IsFamilyMember(t.Name, name)));
    return family?.Name;
  }

  private static ToolUsageDto ResolveOne(
    Tool tool,
    IReadOnlyCollection<Agent> agents,
    IReadOnlyCollection<Skill> skills,
    IReadOnlyCollection<Workflow> workflows)
  {
    var skillUsages = new List<ToolSkillUsageDto>();
    var skillNames = new Dictionary<SkillId, string>();
    foreach (var skill in skills.Where(s => s.IsActive).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
    {
      var link = SkillLink(skill, tool.Name);
      if (link is null)
        continue;

      skillUsages.Add(new ToolSkillUsageDto(
        skill.Id.Value.ToString(),
        skill.Name,
        string.IsNullOrWhiteSpace(skill.DisplayName) ? skill.Name : skill.DisplayName!,
        link));
      skillNames[skill.Id] = skill.Name;
    }

    var agentUsages = new List<ToolAgentUsageDto>();
    var usingAgents = new HashSet<AgentId>();
    foreach (var agent in agents.Where(a => a.IsActive).OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
    {
      var direct = agent.Tools.Any(t => t.IsActive && t.ToolId == tool.Id);
      var viaSkills = agent.Skills
        .Where(s => s.IsActive && skillNames.ContainsKey(s.SkillId))
        .Select(s => skillNames[s.SkillId])
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
        .ToList();

      if (!direct && viaSkills.Count == 0)
        continue;

      agentUsages.Add(new ToolAgentUsageDto(
        agent.Id.Value.ToString(),
        agent.Name,
        string.IsNullOrWhiteSpace(agent.DisplayName) ? agent.Name : agent.DisplayName,
        direct,
        viaSkills));
      usingAgents.Add(agent.Id);
    }

    var workflowUsages = workflows
      .Where(w => w.IsActive)
      .Select(w => new
      {
        Workflow = w,
        Agents = w.Steps
          .Where(step => usingAgents.Contains(step.AgentId))
          .Select(step => AgentLabel(step, agents))
          .Distinct(StringComparer.OrdinalIgnoreCase)
          .ToList(),
      })
      .Where(x => x.Agents.Count > 0)
      .OrderBy(x => x.Workflow.Name, StringComparer.OrdinalIgnoreCase)
      .Select(x => new ToolWorkflowUsageDto(x.Workflow.Id.Value.ToString(), x.Workflow.Name, x.Agents))
      .ToList();

    return new ToolUsageDto(agentUsages, skillUsages, workflowUsages);
  }

  /// <summary>Como a skill leva a tool: vinculo MCP, citacao pelo nome ou nenhum (null).</summary>
  private static string? SkillLink(Skill skill, string toolName)
  {
    var name = toolName.Trim();
    if (name.Length == 0)
      return null;

    if (!string.IsNullOrWhiteSpace(skill.MCPToolName))
    {
      var linked = skill.MCPToolName.Trim();
      if (string.Equals(linked, name, StringComparison.OrdinalIgnoreCase) || IsFamilyMember(linked, name))
        return LinkMcp;
    }

    return Mentions(skill.Description, name) || Mentions(skill.Content, name) ? LinkMention : null;
  }

  /// <summary>O texto cita o nome inteiro: <c>orchestrator_db_read</c> nao casa dentro de
  /// <c>orchestrator_db_read_find</c>, nem <c>get_page</c> dentro de <c>get_pages</c>.</summary>
  private static bool Mentions(string? text, string toolName)
    => !string.IsNullOrWhiteSpace(text)
       && Regex.IsMatch(
         text,
         $"(?<![A-Za-z0-9_-]){Regex.Escape(toolName)}(?![A-Za-z0-9_-])",
         RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
         TimeSpan.FromMilliseconds(200));

  private static bool IsFamilyMember(string memberName, string aggregateName)
    => memberName.Trim().StartsWith(aggregateName + "_", StringComparison.OrdinalIgnoreCase);

  private static string AgentLabel(WorkflowStep step, IReadOnlyCollection<Agent> agents)
  {
    if (!string.IsNullOrWhiteSpace(step.AgentName))
      return step.AgentName;
    return agents.FirstOrDefault(a => a.Id == step.AgentId)?.Name ?? step.AgentId.Value.ToString();
  }
}

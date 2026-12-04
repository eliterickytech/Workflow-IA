using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.Application.Services.Mcp;

/// <summary>
/// A regra UNICA de "este servidor MCP cabe neste projeto?": esta ativo, pertence ao projeto
/// ou ao catalogo compartilhado, e o <c>Requires</c> e satisfeito pelo perfil de capacidades
/// (<c>tracker:linear</c> num projeto Linear, nunca num projeto Jira).
///
/// <para>O <c>Requires</c> do servidor era gravado e editavel, mas nada o consultava: gateway
/// e workflow ofereciam todo servidor ativo a todo projeto. Os dois agora perguntam aqui, do
/// mesmo jeito que as skills perguntam ao <c>SkillApplicability</c>.</para>
/// </summary>
public static class McpServerApplicability
{
  /// <summary>True quando o servidor pode ser oferecido ao projeto do perfil.</summary>
  /// <param name="server">Servidor do catalogo.</param>
  /// <param name="projectId">Projeto de quem pede; nulo quando o chamador ja aplicou o escopo.</param>
  /// <param name="profile">Perfil de capacidades do projeto.</param>
  public static bool IsOfferedTo(McpServerAggregate server, Guid? projectId, UserCapabilityProfile profile)
    => server.IsActive
       && (projectId is null || server.ProjectId is null || server.ProjectId == projectId)
       && CapabilityMatcher.IsApplicable(server.Requires, profile);

  /// <summary>True quando a tool propria do orquestrador pode ser oferecida ao perfil.</summary>
  /// <param name="tool">Tool servida em processo.</param>
  /// <param name="profile">Perfil de capacidades do projeto.</param>
  public static bool IsOfferedTo(NativeMcpTool tool, UserCapabilityProfile profile)
    => CapabilityMatcher.IsApplicable(tool.Requires, profile);
}

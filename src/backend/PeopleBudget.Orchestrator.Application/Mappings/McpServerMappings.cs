using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class McpServerMappings
{
  public static McpServerDto ToDto(this McpServer s) => new(
    s.Id.Value.ToString(),
    s.Name,
    s.Transport,
    s.ServerUrl,
    s.Command,
    s.Args.ToList(),
    new Dictionary<string, string>(s.Environment),
    s.IsActive,
    s.Category.ToString(),
    s.Tools.Select(t => new McpServerToolDto(
      t.Id.Value.ToString(), t.Name, t.Description, t.IsEnabled)).ToList())
  { ProjectId = s.ProjectId, Requires = s.Requires.ToList(), Auth = s.Auth?.ToDto() };

  public static McpServerAuthDto? ToDto(this McpServerAuth a) => a.Mode == EMcpAuthMode.None
    ? null
    : new McpServerAuthDto(
      "userToken", a.EnvVar, a.Header, a.Scheme,
      a.Encoding == EMcpTokenEncoding.BasicColonBase64 ? "basicColonBase64" : "raw",
      a.FallbackIntegration, a.HelpUrl);

  /// <summary>Entrada da tela para o dominio; modo diferente de <c>userToken</c> = sem token.</summary>
  public static McpServerAuth ToDomain(this McpServerAuthDto d)
    => string.Equals(d.Mode, "userToken", StringComparison.OrdinalIgnoreCase)
      ? McpServerAuth.UserToken(
        d.EnvVar, d.Header, d.Scheme,
        string.Equals(d.Encoding, "basicColonBase64", StringComparison.OrdinalIgnoreCase)
          ? EMcpTokenEncoding.BasicColonBase64
          : EMcpTokenEncoding.Raw,
        d.FallbackIntegration, d.HelpUrl)
      : McpServerAuth.None();
}

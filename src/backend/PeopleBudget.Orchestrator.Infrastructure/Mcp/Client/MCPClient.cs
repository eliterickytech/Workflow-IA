using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;

public class MCPClient : IMCPClient
{
  private readonly ISkillRepository _skillRepository;
  private readonly IMcpServerRepository _serverRepository;
  private readonly IUserRepository _userRepository;
  private readonly MCPClientFactory _clientFactory;
  private readonly IMcpCredentialResolver _credentials;
  private readonly ILogger<MCPClient> _logger;

  public MCPClient(
    ISkillRepository skillRepository,
    IMcpServerRepository serverRepository,
    IUserRepository userRepository,
    MCPClientFactory clientFactory,
    IMcpCredentialResolver credentials,
    ILogger<MCPClient> logger)
  {
    _skillRepository = skillRepository;
    _serverRepository = serverRepository;
    _userRepository = userRepository;
    _clientFactory = clientFactory;
    _credentials = credentials;
    _logger = logger;
  }

  public async Task<MCPToolResult> InvokeToolAsync(
    string toolName,
    Dictionary<string, object> parameters,
    CancellationToken ct = default,
    MCPInvocationContext? context = null)
  {
    var skills = await _skillRepository.FindAsync(new ActiveSkillSpecification(), ct);
    var matchingSkills = skills
      .Where(s =>
        string.Equals(s.Name, toolName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(s.MCPToolName, toolName, StringComparison.OrdinalIgnoreCase))
      .ToList();
    var skill = SelectSkill(matchingSkills, context);

    if (skill is not null)
    {
      if (string.IsNullOrWhiteSpace(skill.MCPServerName) || string.IsNullOrWhiteSpace(skill.MCPToolName))
      {
        return new MCPToolResult(false, string.Empty,
          $"Skill '{skill.Name}' is not fully configured for MCP execution.",
          skill.MCPServerName,
          skill.MCPToolName,
          MCPToolAccessModeResolver.Resolve(skill.Name, skill.MCPToolName),
          InvocationSource: context?.InvocationSource);
      }

      var policyValidation = ValidatePolicy(
        skill.MCPServerName,
        skill.Name,
        skill.MCPToolName,
        context);

      if (policyValidation is not null)
        return policyValidation;

      var preparedParameters = ApplyParameterDefaults(parameters, skill.Parameters);
      var auth = await ResolveAuthenticationAsync(skill.MCPServerName, context, ct);
      if (auth.Problem is not null)
        return new MCPToolResult(false, string.Empty, auth.Problem, skill.MCPServerName, skill.MCPToolName,
          MCPToolAccessModeResolver.Resolve(skill.Name, skill.MCPToolName),
          AuthenticationSource: auth.Source, InvocationSource: context?.InvocationSource);

      var result = await _clientFactory.InvokeToolOnServerAsync(
        skill.MCPServerName,
        skill.MCPToolName,
        preparedParameters,
        ct,
        auth.ApiKey,
        auth.Source,
        context?.InvocationSource,
        context);

      return result with
      {
        ServerName = result.ServerName ?? skill.MCPServerName,
        ToolName = result.ToolName ?? skill.MCPToolName,
        AccessMode = MCPToolAccessModeResolver.Resolve(skill.Name, skill.MCPToolName),
        AuthenticationSource = result.AuthenticationSource ?? auth.Source,
        InvocationSource = result.InvocationSource ?? context?.InvocationSource
      };
    }

    var directServer = await _serverRepository.GetAllAsync(ct);
    var allowedServers = context?.AllowedServers is { Count: > 0 } allowed
      ? new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase)
      : null;
    var directMatch = directServer
      .Where(server => server.IsActive && (allowedServers is null || allowedServers.Contains(server.Name)))
      .FirstOrDefault(server =>
        server.Tools.Any(tool =>
          string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase) && tool.IsEnabled));

    if (directMatch is null)
    {
      return new MCPToolResult(
        false,
        string.Empty,
        $"MCP tool '{toolName}' was not found.",
        ToolName: toolName,
        InvocationSource: context?.InvocationSource);
    }

    var directPolicy = ValidatePolicy(directMatch.Name, toolName, toolName, context);
    if (directPolicy is not null)
      return directPolicy;

    var directAuth = await ResolveAuthenticationAsync(directMatch.Name, context, ct);
    if (directAuth.Problem is not null)
      return new MCPToolResult(false, string.Empty, directAuth.Problem, directMatch.Name, toolName,
        MCPToolAccessModeResolver.Resolve(null, toolName),
        AuthenticationSource: directAuth.Source, InvocationSource: context?.InvocationSource);

    return await _clientFactory.InvokeToolOnServerAsync(
      directMatch.Name,
      toolName,
      parameters,
      ct,
      directAuth.ApiKey,
      directAuth.Source,
      context?.InvocationSource,
      context);
  }

  private static Skill? SelectSkill(
    IReadOnlyList<Skill> matchingSkills,
    MCPInvocationContext? context)
  {
    if (matchingSkills.Count == 0)
      return null;

    if (context?.AllowedTools is { Count: > 0 } allowedTools)
    {
      return matchingSkills.FirstOrDefault(skill =>
        allowedTools.Contains(skill.Name, StringComparer.OrdinalIgnoreCase) ||
        (!string.IsNullOrWhiteSpace(skill.MCPToolName) &&
         allowedTools.Contains(skill.MCPToolName, StringComparer.OrdinalIgnoreCase)));
    }

    return matchingSkills.First();
  }

  private static MCPToolResult? ValidatePolicy(
    string? serverName,
    string skillName,
    string? toolName,
    MCPInvocationContext? context)
  {
    var accessMode = MCPToolAccessModeResolver.Resolve(skillName, toolName);

    if (string.Equals(accessMode, "write", StringComparison.OrdinalIgnoreCase) &&
        context?.AllowWrite != true)
    {
      return new MCPToolResult(
        false,
        string.Empty,
        $"MCP tool '{toolName}' requires write access.",
        serverName,
        toolName,
        accessMode,
        InvocationSource: context?.InvocationSource);
    }

    if (context?.AllowedServers is { Count: > 0 } allowedServers &&
        !string.IsNullOrWhiteSpace(serverName) &&
        !allowedServers.Contains(serverName, StringComparer.OrdinalIgnoreCase))
    {
      return new MCPToolResult(
        false,
        string.Empty,
        $"MCP server '{serverName}' is not allowed for this invocation.",
        serverName,
        toolName,
        accessMode,
        InvocationSource: context.InvocationSource);
    }

    return null;
  }

  private static Dictionary<string, object> ApplyParameterDefaults(
    Dictionary<string, object> parameters,
    IReadOnlyCollection<Domain.Aggregates.Skill.SkillParameter> skillParameters)
  {
    var prepared = new Dictionary<string, object>(parameters, StringComparer.OrdinalIgnoreCase);

    foreach (var parameter in skillParameters)
    {
      if (!prepared.ContainsKey(parameter.Name) && parameter.DefaultValue is not null)
        prepared[parameter.Name] = parameter.DefaultValue;
    }

    return prepared;
  }

  /// <summary>
  /// Credencial do usuario para o servidor, resolvida do banco pelo <see cref="IMcpCredentialResolver"/>:
  /// o token cadastrado para o MCP ou o fallback declarado no catalogo. Servidor que pede credencial e
  /// nao tem uma volta com o motivo e NAO e chamado: subir o processo sem token deixava o
  /// <c>azure-devops</c> esperando um login no navegador que nunca acontecia.
  /// </summary>
  private async Task<McpAuthContext> ResolveAuthenticationAsync(
    string serverName,
    MCPInvocationContext? context,
    CancellationToken ct)
  {
    var server = await _serverRepository.GetByNameAsync(serverName, ct);

    if (context?.UserId is null)
      return server?.RequiresUserToken == true
        ? new McpAuthContext(null, "none", $"O MCP '{serverName}' precisa do token de um usuario, e a chamada nao tem usuario.")
        : new McpAuthContext(null, "none");

    var user = await _userRepository.GetByIdAsync(context.UserId, ct);
    if (user is null)
      return new McpAuthContext(null, "none");

    var source = $"user:{user.PrimaryEmail}";
    if (server is null)
      return new McpAuthContext(null, source);

    var resolution = await _credentials.ResolveAsync(context.UserId.Value, server, context.ProjectId, ct);
    return resolution.Credential is { } credential
      ? new McpAuthContext(credential.Token, $"{source}:{credential.Source}")
      : new McpAuthContext(null, source, resolution.Problem);
  }

  private sealed record McpAuthContext(string? ApiKey, string Source, string? Problem = null);
}


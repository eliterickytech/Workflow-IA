using System.Text;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Shared.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

/// <summary>
/// Ponte HTTP do hook para o gate de approval do orquestrador (plan.md sec.12.4/12.5). Envia o
/// header <c>X-Approval-Token</c> (segredo por sessao em <c>PB_APPROVAL_TOKEN</c>, injetado no launch
/// da CLI) e aguarda ate o deadline do adapter (menor que o timeout do hook da CLI). FAIL-CLOSED:
/// qualquer falha/timeout/rede vira Deny — o metodo nunca lanca.
/// </summary>
public sealed class ToolApprovalClient : IToolApprovalClient
{
  private const string TokenHeader = "X-Approval-Token";
  private const string TokenEnvVar = "PB_APPROVAL_TOKEN";

  /// <summary>Injetada no launch por <c>CliApprovalLaunch</c> com a CLI que esta rodando.</summary>
  private const string CliToolEnvVar = "PB_CLI_TOOL";

  /// <summary>Deadline do adapter: menor que o timeout do hook (180s) e maior que o do servico (120s).</summary>
  private static readonly TimeSpan AdapterDeadline = TimeSpan.FromSeconds(150);

  public ToolApprovalOutcome Decide(ToolApprovalQuery query)
  {
    try
    {
      using var http = new HttpClient { Timeout = AdapterDeadline };

      var token = Environment.GetEnvironmentVariable(TokenEnvVar);
      if (!string.IsNullOrWhiteSpace(token))
        http.DefaultRequestHeaders.Add(TokenHeader, token);

      var url = $"{HookEnvironment.ApiBaseUrl()}/internal/approvals/tool";
      using var content = new StringContent(BuildBody(query, ResolveCliTool(),
        Environment.GetEnvironmentVariable(CliExecutionRole.ExecutionEnvVar),
        Environment.GetEnvironmentVariable(CliExecutionRole.AgentEnvVar)).ToJsonString(), Encoding.UTF8, "application/json");
      using var resp = http.PostAsync(url, content).GetAwaiter().GetResult();

      if (!resp.IsSuccessStatusCode)
        return Deny($"approval endpoint returned {(int)resp.StatusCode}");

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      if (JsonNode.Parse(raw) is not JsonObject json)
        return Deny("approval response was not a JSON object");

      var decision = (json["decision"] as JsonValue)?.GetValue<string>();
      var reason = (json["reason"] as JsonValue)?.TryGetValue<string>(out var r) == true ? r : null;

      return string.Equals(decision, "allow", StringComparison.OrdinalIgnoreCase)
        ? new ToolApprovalOutcome(true, reason)
        : new ToolApprovalOutcome(false, reason ?? "denied by approval gate");
    }
    catch (Exception ex)
    {
      return Deny($"fail-closed: {ex.Message}");
    }
  }

  public static JsonObject BuildBody(ToolApprovalQuery query, string? cliTool = null, string? executionId = null, string? agentName = null)
  {
    var body = new JsonObject
    {
      ["route"] = cliTool == "api" ? "api" : "cli",
      ["toolName"] = query.ToolName,
      ["cwd"] = query.Cwd
    };

    if (!string.IsNullOrWhiteSpace(cliTool) && cliTool != "api")
      body["cliTool"] = cliTool;

    if (Guid.TryParse(executionId, out var execution)) body["executionId"] = execution.ToString();
    if (!string.IsNullOrWhiteSpace(agentName)) body["agentName"] = agentName;

    if (Guid.TryParse(query.SessionId, out var sessionId))
      body["sessionId"] = sessionId.ToString();

    if (!string.IsNullOrWhiteSpace(query.ToolInputJson) && JsonNode.Parse(query.ToolInputJson) is JsonObject toolInput)
      body["toolInput"] = toolInput;

    return body;
  }

  /// <summary>
  /// Qual CLI disparou o hook, de <c>PB_CLI_TOOL</c>. O gate serve as quatro ferramentas
  /// (claude, codex, gemini, copilot) e o mesmo ma-hooks atende as quatro, entao a
  /// identificacao so pode vir de quem lancou o processo.
  ///
  /// Sem a env, devolve <c>null</c> e o campo sai do corpo: o DTO do gate aceita
  /// <c>cliTool</c> nulo, e "nao informado" e um dado honesto. Chutar uma ferramenta
  /// aqui seria pior que omitir — a auditoria registraria uma aprovacao no nome da CLI
  /// errada, sem nenhum sinal de que foi um palpite.
  /// </summary>
  private static string? ResolveCliTool()
  {
    var tool = Environment.GetEnvironmentVariable(CliToolEnvVar);
    return string.IsNullOrWhiteSpace(tool) ? null : tool.Trim().ToLowerInvariant();
  }

  private static ToolApprovalOutcome Deny(string reason) => new(false, reason);
}

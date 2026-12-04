using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

/// <summary>
/// <c>PUT /api/executions/{id}/step-runs</c> com o Bearer da sessao, o mesmo dos hook-events.
/// Falha silenciosa: sem token, API fora, timeout ou recusa devolvem false, nunca excecao.
/// </summary>
/// <param name="state">Estado local, de onde sai o Bearer.</param>
/// <param name="handler">Transporte HTTP; existe para teste.</param>
public sealed class OrchestratorStepRunClient(
  PeopleBudgetHomeState state,
  HttpMessageHandler? handler = null) : IStepRunReporter
{
  /// <summary>Teto de espera: o Stop do Copilot tem 15s para todos os hooks do evento.</summary>
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

  private readonly HttpClient _http = (handler is null ? new HttpClient() : new HttpClient(handler))
    .WithTimeout(Timeout);

  /// <inheritdoc />
  public bool Report(string executionId, ExternalStepRunReport report)
  {
    var token = state.LoadBearer();
    if (token is null) return false;

    try
    {
      var body = new JsonObject
      {
        ["agentName"] = report.AgentName,
        ["stepOrder"] = report.StepOrder,
        ["turnIndex"] = report.TurnIndex,
        ["startedAt"] = report.StartedAt?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        ["endedAt"] = report.EndedAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        ["tokensUsed"] = (int)Math.Min(int.MaxValue, Math.Max(0, report.TokensUsed)),
        ["costUsd"] = null,
        ["turns"] = report.Turns,
        ["outputSummary"] = report.OutputSummary,
        ["executionMode"] = "Cli",
        ["apiDurationMs"] = report.ApiDurationMs,
        ["tokensNotMeasured"] = report.TokensNotMeasured,
        ["usageSource"] = report.UsageSource,
        ["inputTokens"] = report.InputTokens,
        ["outputTokens"] = report.OutputTokens,
        ["cacheReadTokens"] = report.CacheReadTokens,
        ["cacheWriteTokens"] = report.CacheWriteTokens,
      };

      var url = $"{HookEnvironment.ApiBaseUrl()}/api/executions/{Uri.EscapeDataString(executionId)}/step-runs";
      using var put = new HttpRequestMessage(HttpMethod.Put, url)
      {
        Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
      };
      put.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

      using var resp = _http.Send(put, HttpCompletionOption.ResponseHeadersRead);
      return resp.IsSuccessStatusCode;
    }
    catch (Exception)
    {
      return false;
    }
  }
}

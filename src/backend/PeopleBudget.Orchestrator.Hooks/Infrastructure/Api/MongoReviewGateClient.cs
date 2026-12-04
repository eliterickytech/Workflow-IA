using System.Net.Http.Headers;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

public sealed class MongoReviewGateClient(PeopleBudgetHomeState state) : IMongoReviewGateClient
{
  public MongoReviewGateResult Check(string executionId, string repository, string revision)
  {
    var token = state.LoadBearer();
    if (token is null) return new(false, "Token do harness indisponivel para validar revisao MongoDB.");
    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      using var response = http.PostAsJsonAsync($"{HookEnvironment.ApiBaseUrl()}/api/mongo-reviews/check",
        new { executionId, repository, revision }).GetAwaiter().GetResult();
      if (!response.IsSuccessStatusCode) return new(false, $"Validacao MongoDB indisponivel: HTTP {(int)response.StatusCode}.");
      return response.Content.ReadFromJsonAsync<MongoReviewGateResult>().GetAwaiter().GetResult()
        ?? new(false, "Resposta invalida da validacao MongoDB.");
    }
    catch (Exception) { return new(false, "API indisponivel para validar revisao MongoDB antes do commit."); }
  }
}

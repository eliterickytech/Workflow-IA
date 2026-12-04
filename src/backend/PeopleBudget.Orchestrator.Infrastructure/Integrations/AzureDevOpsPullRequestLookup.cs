using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// <see cref="IPullRequestLookup"/> sobre a REST do Azure Repos
/// (<c>GET {org}/{project}/_apis/git/repositories/{repo}/pullrequests</c>, api-version 7.0), com
/// <c>searchCriteria.status=all</c> para trazer ativos, concluidos e abandonados.
/// Falha de rede ou status nao 2xx vira <see cref="PullRequestLookupResult.Error"/>, nunca excecao.
/// </summary>
public sealed class AzureDevOpsPullRequestLookup : IPullRequestLookup
{
  private const string RefPrefix = "refs/heads/";
  private readonly HttpClient _http;

  public AzureDevOpsPullRequestLookup(HttpClient http)
  {
    _http = http;
    if (_http.Timeout > TimeSpan.FromSeconds(15)) _http.Timeout = TimeSpan.FromSeconds(15);
  }

  public async Task<PullRequestLookupResult> FindBySourceBranchAsync(
    PullRequestLookupRequest request, CancellationToken ct = default)
  {
    var url = $"{OrganizationUrl(request.Organization)}"
      + $"/{Uri.EscapeDataString(request.Project)}/_apis/git/repositories/{Uri.EscapeDataString(request.Repository)}"
      + $"/pullrequests?searchCriteria.sourceRefName={Uri.EscapeDataString(RefPrefix + request.SourceBranch)}"
      + "&searchCriteria.status=all&api-version=7.0";

    try
    {
      using var message = new HttpRequestMessage(HttpMethod.Get, url);
      message.Headers.Authorization = new AuthenticationHeaderValue("Basic",
        Convert.ToBase64String(Encoding.UTF8.GetBytes($":{request.Pat}")));
      message.Headers.Accept.ParseAdd("application/json");

      using var response = await _http.SendAsync(message, ct);
      if (!response.IsSuccessStatusCode)
        return new PullRequestLookupResult([], $"Azure DevOps respondeu {(int)response.StatusCode}.");

      await using var stream = await response.Content.ReadAsStreamAsync(ct);
      using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
      return new PullRequestLookupResult(WithWebUrl(Parse(json.RootElement), request));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      return new PullRequestLookupResult([], $"Azure DevOps indisponivel: {ex.Message}");
    }
  }

  /// <summary>Endereco da organizacao: o cadastro guarda tanto o nome (<c>totvstfs</c>) quanto a
  /// URL completa (<c>https://dev.azure.com/totvstfs</c>).</summary>
  /// <param name="organization">Valor cadastrado.</param>
  internal static string OrganizationUrl(string organization)
  {
    var trimmed = organization.Trim().TrimEnd('/');
    return trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase)
      ? trimmed
      : $"https://dev.azure.com/{Uri.EscapeDataString(trimmed)}";
  }

  /// <summary>Le o <c>value[]</c> da resposta do Azure Repos.</summary>
  /// <param name="root">Raiz do JSON.</param>
  internal static IReadOnlyList<PullRequestSummary> Parse(JsonElement root)
  {
    if (!root.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Array) return [];

    var result = new List<PullRequestSummary>();
    foreach (var pr in value.EnumerateArray())
    {
      var id = pr.TryGetProperty("pullRequestId", out var idNode) && idNode.TryGetInt32(out var n) ? n : 0;
      result.Add(new PullRequestSummary(
        id,
        Text(pr, "status").ToLowerInvariant(),
        Strip(Text(pr, "sourceRefName")),
        Strip(Text(pr, "targetRefName")),
        pr.TryGetProperty("repository", out var repo) && repo.TryGetProperty("webUrl", out var web)
          ? $"{web.GetString()}/pullrequest/{id}"
          : null,
        pr.TryGetProperty("creationDate", out var created) && created.ValueKind == JsonValueKind.String
          && created.TryGetDateTimeOffset(out var at)
          ? at
          : null));
    }
    return result;
  }

  /// <summary>A listagem de PRs do Azure Repos nem sempre traz <c>repository.webUrl</c>; sem ele a
  /// URL e montada do cadastro (organizacao, projeto e repositorio), no formato que o Azure exibe.</summary>
  /// <param name="pullRequests">PRs lidos da resposta.</param>
  /// <param name="request">Consulta feita.</param>
  internal static IReadOnlyList<PullRequestSummary> WithWebUrl(
    IReadOnlyList<PullRequestSummary> pullRequests, PullRequestLookupRequest request)
    => pullRequests
      .Select(pr => pr.Url is not null || pr.Id <= 0
        ? pr
        : pr with
        {
          Url = $"{OrganizationUrl(request.Organization)}/{Uri.EscapeDataString(request.Project)}"
            + $"/_git/{Uri.EscapeDataString(request.Repository)}/pullrequest/{pr.Id}",
        })
      .ToList();

  private static string Text(JsonElement node, string name)
    => node.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

  private static string Strip(string reference)
    => reference.StartsWith(RefPrefix, StringComparison.OrdinalIgnoreCase) ? reference[RefPrefix.Length..] : reference;
}

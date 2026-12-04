using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Shared.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Fabrica UNICA do HttpClient autenticado no Jira do usuario (tracker das
/// settings do wizard, PAT decifrado via DataProtection) — compartilhada por
/// JiraIssueReader e JiraIssueWriter para nao duplicar a auth:
/// - Server/DC (TOTVS): Bearer PAT + UA de browser + Origin/Referer/X-Atlassian-Token
///   (a borda Cloudflare devolve 403 para UA de bot);
/// - Cloud (*.atlassian.net): Basic (email:token).
/// Null = usuario sem tracker Jira configurado ou falha ao decifrar.
///
/// <para>A credencial vem do resolvedor unico
/// (<see cref="IIntegrationCredentialProvider"/>): esta fabrica cuida do TRANSPORTE HTTP —
/// cabecalhos, Cloudflare, Basic x Bearer — e nao de onde a credencial mora.</para>
/// </summary>
public sealed class JiraUserClientFactory
{
  private const string BrowserUserAgent =
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

  private readonly IIntegrationCredentialProvider _credentials;
  private readonly ILogger<JiraUserClientFactory> _logger;

  public JiraUserClientFactory(
    IIntegrationCredentialProvider credentials, ILogger<JiraUserClientFactory> logger)
  {
    _credentials = credentials;
    _logger = logger;
  }

  public sealed record JiraClient(HttpClient Http, string Host) : IDisposable
  {
    public void Dispose() => Http.Dispose();
  }

  /// <summary>Cliente pronto para {host}/rest/api/2/... O chamador faz Dispose.</summary>
  public async Task<JiraClient?> CreateAsync(string userId, string issueKey, CancellationToken ct = default)
  {
    if (!Guid.TryParse(userId, out var owner))
    {
      _logger.LogInformation("Jira: identificador de usuario invalido '{UserId}'.", userId);
      return null;
    }

    var credential = await _credentials.GetAsync(IntegrationEnvironment.Jira, owner, ct: ct);
    if (credential is null || string.IsNullOrWhiteSpace(credential.Url))
    {
      _logger.LogInformation("Jira: usuario {UserId} sem tracker Jira configurado.", userId);
      return null;
    }

    var pat = credential.Secret;
    var host = credential.Url.TrimEnd('/');
    if (!host.StartsWith("http", StringComparison.OrdinalIgnoreCase)) host = "https://" + host;
    var isCloud = host.Contains(".atlassian.net", StringComparison.OrdinalIgnoreCase);

    var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
    http.DefaultRequestHeaders.UserAgent.ParseAdd(BrowserUserAgent);
    http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    if (isCloud)
    {
      var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credential.User}:{pat}"));
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basic);
    }
    else
    {
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pat);
      http.DefaultRequestHeaders.Add("Origin", host);
      http.DefaultRequestHeaders.Add("Referer", $"{host}/browse/{issueKey}");
      http.DefaultRequestHeaders.Add("X-Atlassian-Token", "no-check");
    }

    return new JiraClient(http, host);
  }
}

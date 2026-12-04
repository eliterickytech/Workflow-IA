using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Faz um handshake autenticado e leve com cada provider para validar as
/// credenciais do wizard (RIC-17). Best-effort: sucesso HTTP 2xx = OK; 401/403 =
/// credencial invalida; demais = falha com o status. Nunca lanca por credencial.
///
/// Jira tem dois "sabores" com autenticacao diferente:
///   - Cloud (*.atlassian.net): REST v3 + Basic base64(email:apiToken).
///   - Server/Data Center (on-prem, ex.: jiraproducao.totvs.com.br): REST v2 +
///     Bearer &lt;PAT&gt; (Personal Access Token, Jira 8.14+).
/// Escolhemos a estrategia pelo host e, se a credencial for recusada, tentamos a
/// outra automaticamente — assim o mesmo campo PAT/token serve para os dois.
/// </summary>
public sealed class HttpConnectionTester : IConnectionTester
{
  private const string UserAgent =
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

  private readonly HttpClient _http;
  private readonly ILogger<HttpConnectionTester> _logger;

  public HttpConnectionTester(HttpClient http, ILogger<HttpConnectionTester> logger)
  {
    _http = http;
    _logger = logger;
  }

  public async Task<TestConnectionResult> TestAsync(ConnectionTestInput input, CancellationToken ct)
  {
    var provider = (input.Provider ?? string.Empty).Trim().ToLowerInvariant();
    var isRepository = string.Equals(input.Kind, "repository", StringComparison.OrdinalIgnoreCase);

    if (provider == "jira" && string.IsNullOrWhiteSpace(input.Host))
      return new TestConnectionResult(false, "Informe a URL da instancia (host).");
    if (provider == "azuredevops" && string.IsNullOrWhiteSpace(input.Organization))
      return new TestConnectionResult(false, "Informe a organizacao.");
    if (string.IsNullOrWhiteSpace(input.Pat))
      return new TestConnectionResult(false, "Informe o PAT.");

    List<Func<HttpRequestMessage>> attempts;
    try
    {
      attempts = BuildRequests(provider, isRepository, input);
    }
    catch (NotSupportedException ex)
    {
      return new TestConnectionResult(false, ex.Message);
    }
    catch (UriFormatException)
    {
      return new TestConnectionResult(false, "URL da instancia invalida.");
    }

    TestConnectionResult lastFailure = new(false, "Falha ao validar credenciais.");
    foreach (var buildRequest in attempts)
    {
      try
      {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));
        using var request = buildRequest();
        using var response = await _http.SendAsync(request, cts.Token);

        if (response.IsSuccessStatusCode)
          return new TestConnectionResult(true, "Conexao OK — credenciais validas.");

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
          lastFailure = new TestConnectionResult(false, $"Credenciais invalidas (HTTP {(int)response.StatusCode}).");
          continue;
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
          lastFailure = new TestConnectionResult(false, "Recurso nao encontrado (verifique host/organizacao).");
          continue;
        }

        return new TestConnectionResult(false, $"Falhou: HTTP {(int)response.StatusCode}.");
      }
      catch (TaskCanceledException)
      {
        return new TestConnectionResult(false, "Tempo esgotado ao conectar (15s).");
      }
      catch (HttpRequestException ex)
      {
        _logger.LogWarning(ex, "Falha de rede no teste de conexao ({Provider}).", provider);
        return new TestConnectionResult(false, "Erro de rede ao conectar. Verifique host/rede.");
      }
    }

    return lastFailure;
  }

  private static List<Func<HttpRequestMessage>> BuildRequests(string provider, bool isRepository, ConnectionTestInput i)
  {
    switch (provider)
    {
      case "jira":
      {
        var host = (i.Host ?? string.Empty).TrimEnd('/');
        var isCloud = host.Contains("atlassian.net", StringComparison.OrdinalIgnoreCase);

        HttpRequestMessage Cloud()
        {
          var req = new HttpRequestMessage(HttpMethod.Get, $"{host}/rest/api/3/myself");
          req.Headers.Authorization = Basic(i.User, i.Pat);
          req.Headers.Accept.ParseAdd("application/json");
          req.Headers.UserAgent.ParseAdd(UserAgent);
          return req;
        }

        HttpRequestMessage Server()
        {
          var req = new HttpRequestMessage(HttpMethod.Get, $"{host}/rest/api/2/myself");
          req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", i.Pat);
          req.Headers.Accept.ParseAdd("application/json");
          req.Headers.UserAgent.ParseAdd(UserAgent);
          return req;
        }

        return isCloud
          ? new List<Func<HttpRequestMessage>> { Cloud, Server }
          : new List<Func<HttpRequestMessage>> { Server, Cloud };
      }
      case "linear":
      {
        return new List<Func<HttpRequestMessage>>
        {
          () =>
          {
            var req = new HttpRequestMessage(HttpMethod.Post, "https://api.linear.app/graphql");
            req.Headers.TryAddWithoutValidation("Authorization", i.Pat);
            req.Content = new StringContent("{\"query\":\"{ viewer { id } }\"}", Encoding.UTF8, "application/json");
            return req;
          },
        };
      }
      case "github":
      {
        return new List<Func<HttpRequestMessage>>
        {
          () =>
          {
            var req = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", i.Pat);
            req.Headers.UserAgent.ParseAdd(UserAgent);
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            return req;
          },
        };
      }
      case "bitbucket":
      {
        return new List<Func<HttpRequestMessage>>
        {
          () =>
          {
            var req = new HttpRequestMessage(HttpMethod.Get, "https://api.bitbucket.org/2.0/user");
            req.Headers.Authorization = Basic(i.User, i.Pat);
            req.Headers.UserAgent.ParseAdd(UserAgent);
            return req;
          },
        };
      }
      case "gitlab":
      {
        var host = string.IsNullOrWhiteSpace(i.Host) ? "https://gitlab.com" : i.Host.TrimEnd('/');
        return new List<Func<HttpRequestMessage>>
        {
          () =>
          {
            var req = new HttpRequestMessage(HttpMethod.Get, $"{host}/api/v4/user");
            req.Headers.TryAddWithoutValidation("PRIVATE-TOKEN", i.Pat);
            req.Headers.UserAgent.ParseAdd(UserAgent);
            return req;
          },
        };
      }
      case "azuredevops":
      {
        var org = (i.Organization ?? string.Empty).Trim('/');
        var apiPath = isRepository ? "git/repositories" : "projects";
        return new List<Func<HttpRequestMessage>>
        {
          () =>
          {
            var req = new HttpRequestMessage(HttpMethod.Get,
              $"https://dev.azure.com/{org}/_apis/{apiPath}?api-version=7.0&$top=1");
            req.Headers.Authorization = Basic(string.Empty, i.Pat);
            req.Headers.Accept.ParseAdd("application/json");
            req.Headers.UserAgent.ParseAdd(UserAgent);
            return req;
          },
        };
      }
      default:
        throw new NotSupportedException($"Provider '{provider}' nao suportado para teste.");
    }
  }

  private static AuthenticationHeaderValue Basic(string user, string pat)
    => new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{pat}")));
}

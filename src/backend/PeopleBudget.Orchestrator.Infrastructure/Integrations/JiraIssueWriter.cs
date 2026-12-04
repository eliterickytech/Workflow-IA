using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Escrita no Jira com o tracker do usuario (auth via JiraUserClientFactory).
/// Publicacao do Spec Assistant: SEMPRE atualiza a descricao (PUT fields), o
/// texto ja vem convertido para JIRA WIKI MARKUP.
/// </summary>
public sealed class JiraIssueWriter : IJiraIssueWriter
{
  private readonly JiraUserClientFactory _factory;
  private readonly ILogger<JiraIssueWriter> _logger;

  public JiraIssueWriter(JiraUserClientFactory factory, ILogger<JiraIssueWriter> logger)
  {
    _factory = factory;
    _logger = logger;
  }

  public async Task<JiraPublishResult> UpdateDescriptionAsync(
    string userId, string issueKey, string wikiDescription, CancellationToken ct = default)
  {
    try
    {
      using var client = await _factory.CreateAsync(userId, issueKey, ct);
      if (client is null)
        return new JiraPublishResult(false, "Tracker Jira nao configurado (Configuracao pessoal).", null);

      var body = new JsonObject
      {
        ["fields"] = new JsonObject { ["description"] = wikiDescription },
      };

      var url = $"{client.Host}/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}";
      using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
      using var resp = await client.Http.PutAsync(url, content, ct);

      if (!resp.IsSuccessStatusCode)
      {
        var detail = await resp.Content.ReadAsStringAsync(ct);
        _logger.LogWarning("JiraIssueWriter: PUT {Key} -> HTTP {Status}: {Detail}",
          issueKey, (int)resp.StatusCode, detail[..Math.Min(400, detail.Length)]);
        return new JiraPublishResult(false, $"Jira retornou HTTP {(int)resp.StatusCode} ao atualizar a descricao.", null);
      }

      return new JiraPublishResult(true, null, $"{client.Host}/browse/{issueKey}");
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "JiraIssueWriter: erro ao publicar {Key}.", issueKey);
      return new JiraPublishResult(false, "Falha inesperada ao publicar no Jira.", null);
    }
  }

  public async Task<JiraCommentResult> AddCommentAsync(
    string userId, string issueKey, string wikiBody, CancellationToken ct = default)
  {
    try
    {
      using var client = await _factory.CreateAsync(userId, issueKey, ct);
      if (client is null)
        return new JiraCommentResult(false, "Tracker Jira nao configurado (Configuracao pessoal).", null);

      var url = $"{client.Host}/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/comment";
      var body = new JsonObject { ["body"] = wikiBody };
      using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
      using var resp = await client.Http.PostAsync(url, content, ct);

      var raw = await resp.Content.ReadAsStringAsync(ct);
      if (!resp.IsSuccessStatusCode)
      {
        _logger.LogWarning("JiraIssueWriter: POST comment {Key} -> HTTP {Status}: {Detail}",
          issueKey, (int)resp.StatusCode, raw[..Math.Min(400, raw.Length)]);
        return new JiraCommentResult(false, $"Jira retornou HTTP {(int)resp.StatusCode} ao criar comentario.", null);
      }

      var id = (JsonNode.Parse(raw) as JsonObject)?["id"]?.GetValue<string>();
      return new JiraCommentResult(true, null, id);
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "JiraIssueWriter: erro ao comentar {Key}.", issueKey);
      return new JiraCommentResult(false, "Falha inesperada ao criar comentario no Jira.", null);
    }
  }

  public async Task<JiraCommentResult> UpdateCommentAsync(
    string userId, string issueKey, string commentId, string wikiBody, CancellationToken ct = default)
  {
    try
    {
      using var client = await _factory.CreateAsync(userId, issueKey, ct);
      if (client is null)
        return new JiraCommentResult(false, "Tracker Jira nao configurado (Configuracao pessoal).", null);

      var url = $"{client.Host}/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/comment/{Uri.EscapeDataString(commentId)}";
      var body = new JsonObject { ["body"] = wikiBody };
      using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
      using var resp = await client.Http.PutAsync(url, content, ct);

      if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
        return new JiraCommentResult(false, "Comentario nao existe mais.", null);

      if (!resp.IsSuccessStatusCode)
      {
        var detail = await resp.Content.ReadAsStringAsync(ct);
        _logger.LogWarning("JiraIssueWriter: PUT comment {Key}/{CommentId} -> HTTP {Status}: {Detail}",
          issueKey, commentId, (int)resp.StatusCode, detail[..Math.Min(400, detail.Length)]);
        return new JiraCommentResult(false, $"Jira retornou HTTP {(int)resp.StatusCode} ao atualizar comentario.", commentId);
      }

      return new JiraCommentResult(true, null, commentId);
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "JiraIssueWriter: erro ao atualizar comentario {Key}/{CommentId}.", issueKey, commentId);
      return new JiraCommentResult(false, "Falha inesperada ao atualizar comentario no Jira.", commentId);
    }
  }
}

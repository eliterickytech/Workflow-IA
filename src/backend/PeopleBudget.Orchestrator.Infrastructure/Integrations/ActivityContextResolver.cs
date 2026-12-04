using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Monta o contexto da atividade a partir da issue do tracker.
///
/// Usa o PAT **do usuario dono da execucao** (`IJiraIssueReader`), nunca uma credencial
/// compartilhada. Antes lia host e token de um registro em `mcp_servers`, o que significava uma
/// credencial para todo mundo: a acao de qualquer pessoa sairia no nome do dono do PAT e o
/// historico da issue mentiria sobre quem fez o que (RIC-133).
///
/// A leitura nao usa MCP — nunca usou. O registro de MCP servia apenas como lugar onde host e
/// token estavam guardados, e a chamada sempre foi REST.
/// </summary>
public class ActivityContextResolver : IActivityContextResolver
{
  private const int MaxComments = 3;

  private static readonly Regex IssueKeyRegex =
    new(@"\b[A-Z][A-Z0-9]+-\d+\b", RegexOptions.Compiled);

  private readonly IJiraIssueReader _issues;
  private readonly ILogger<ActivityContextResolver> _logger;

  public ActivityContextResolver(IJiraIssueReader issues, ILogger<ActivityContextResolver> logger)
  {
    _issues = issues;
    _logger = logger;
  }

  public async Task<string> ResolveAsync(
    string activity,
    string? requestedContext,
    string? ownerUserId = null,
    CancellationToken ct = default)
  {
    var informed = requestedContext?.Trim();

    if (!string.IsNullOrWhiteSpace(informed))
    {
      var comments = await TryReadCommentsAsync(activity, ownerUserId, ct);
      return string.IsNullOrWhiteSpace(comments) ? informed : $"{informed}\n\n{comments}";
    }

    var issueKey = ExtractIssueKey(activity);
    if (issueKey == null)
    {
      throw new DomainException(
        "Nao foi possivel identificar a chave da issue na atividade para buscar o contexto " +
        "automaticamente. Informe o campo context no request ou use uma atividade contendo a issue.");
    }

    if (string.IsNullOrWhiteSpace(ownerUserId))
    {
      throw new DomainException(
        $"Nao ha usuario associado a execucao para buscar o contexto da issue '{issueKey}'. " +
        "O contexto e lido com o tracker configurado do usuario; informe o campo context no request.");
    }

    var issue = await _issues.GetIssueAsync(ownerUserId, issueKey, ct);
    if (issue == null)
    {
      _logger.LogWarning(
        "Nao foi possivel ler a issue {IssueKey} com o tracker do usuario {UserId}.",
        issueKey, ownerUserId);

      throw new DomainException(
        $"Nao foi possivel buscar o contexto da issue '{issueKey}' no tracker. Verifique o " +
        "tracker configurado em Configuracao pessoal (host e PAT do seu usuario) ou informe o " +
        "campo context no request.");
    }

    return BuildContext(issue);
  }

  /// <summary>
  /// Busca os comentarios da issue para ANEXAR ao contexto informado (RIC-227, Frente 3).
  ///
  /// O disparo pelo Portal sempre manda a descricao da atividade como contexto, e o metodo
  /// saia ali mesmo — os comentarios nunca chegavam ao agente. So que o refinamento de
  /// negocio e publicado na DESCRICAO da issue e o refinamento tecnico (SDD) nos
  /// COMENTARIOS: sem eles, o Arquiteto nao tem como reconhecer um SDD que ja existe e
  /// reescreve tudo do zero.
  ///
  /// Falha aqui nao derruba a execucao: contexto informado ja e suficiente para trabalhar,
  /// e tracker fora do ar nao pode impedir a atividade de rodar — apenas desliga o atalho.
  /// </summary>
  private async Task<string?> TryReadCommentsAsync(
    string activity,
    string? ownerUserId,
    CancellationToken ct)
  {
    var issueKey = ExtractIssueKey(activity);

    if (issueKey is null || string.IsNullOrWhiteSpace(ownerUserId))
      return null;

    try
    {
      var issue = await _issues.GetIssueAsync(ownerUserId, issueKey, ct);

      if (issue is null || issue.Comments.Count == 0)
        return null;

      return BuildCommentsSection(issue);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(
        ex,
        "Nao foi possivel ler os comentarios da issue {IssueKey}; a execucao segue com o contexto informado.",
        issueKey);

      return null;
    }
  }

  private static string BuildCommentsSection(JiraIssueContext issue)
  {
    var builder = new StringBuilder();
    builder.AppendLine($"Comentarios da issue {issue.Key} (mais recentes primeiro):");

    foreach (var comment in issue.Comments.Take(MaxComments))
    {
      if (string.IsNullOrWhiteSpace(comment.Body)) continue;

      builder.AppendLine(string.IsNullOrWhiteSpace(comment.Author)
        ? $"- {comment.Body.Trim()}"
        : $"- {comment.Author}: {comment.Body.Trim()}");
    }

    return builder.ToString().TrimEnd();
  }

  private static string? ExtractIssueKey(string activity)
  {
    if (string.IsNullOrWhiteSpace(activity)) return null;
    var match = IssueKeyRegex.Match(activity.ToUpperInvariant());
    return match.Success ? match.Value : null;
  }

  private static string BuildContext(JiraIssueContext issue)
  {
    var builder = new StringBuilder();
    builder.AppendLine($"Issue: {issue.Key}");

    if (!string.IsNullOrWhiteSpace(issue.Summary))
      builder.AppendLine($"Summary: {issue.Summary}");

    if (!string.IsNullOrWhiteSpace(issue.Description))
    {
      builder.AppendLine("Description:");
      builder.AppendLine(issue.Description.Trim());
    }

    if (issue.Comments.Count > 0)
    {
      builder.AppendLine("Comments:");
      foreach (var comment in issue.Comments.Take(MaxComments))
      {
        if (string.IsNullOrWhiteSpace(comment.Body)) continue;
        builder.AppendLine(string.IsNullOrWhiteSpace(comment.Author)
          ? $"- {comment.Body.Trim()}"
          : $"- {comment.Author}: {comment.Body.Trim()}");
      }
    }

    return builder.ToString().TrimEnd();
  }
}

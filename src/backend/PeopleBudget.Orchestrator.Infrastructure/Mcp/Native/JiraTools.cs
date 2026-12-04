using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>Tools MCP do Jira Server/DC (RIC-190). Cada metodo vira uma tool
/// anunciada no handshake tools/list; a execucao delega ao
/// <see cref="IJiraIssueService"/> (Bearer + headers anti-WAF ja validados).
/// Erros de negocio (<see cref="DomainException"/>) viram <see cref="McpException"/>
/// com mensagem limpa — nunca stack trace.
///
/// Vive na Infrastructure (RIC-205) porque os DOIS hosts a anunciam: o executavel
/// <c>pb-mcp</c> por stdio (fallback offline) e a propria API em <c>/mcp</c>. O que
/// muda entre eles e so de onde vem a credencial do Jira — env injetada pelo pool
/// no stdio, usuario autenticado na API.
///
/// <para>As tools de horas, transicao, criacao e relatorio semanal substituem o REST que as
/// skills <c>jira-connector</c> e <c>weekly-leader-report</c> faziam com <c>JIRA_HOST</c> e
/// <c>JIRA_API_TOKEN</c> do ambiente.</para></summary>
[McpServerToolType]
public sealed class JiraTools
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  /// <summary>Teto por anexo: video de tela e dump de banco nao ajudam a analise e enchem o disco.</summary>
  internal const long MaxAttachmentBytes = 25L * 1024 * 1024;

  /// <summary>Teto por chamada, somando os anexos baixados.</summary>
  internal const long MaxDownloadBytes = 100L * 1024 * 1024;

  private readonly IJiraIssueService _jira;
  private readonly IJiraAttachmentStore? _attachments;

  public JiraTools(IJiraIssueService jira, IJiraAttachmentStore? attachments = null)
  {
    _jira = jira;
    _attachments = attachments;
  }

  [McpServerTool(Name = "jira_get_issue")]
  [Description("Busca uma issue do Jira pela chave (ex.: DRHCALCORC-3901). Retorna JSON com key, summary, description, sprint, status, storyPoints, url (link da issue), issueType, assignee, priority, labels, comments e attachments (id, fileName, mimeType, size).")]
  public Task<string> GetIssueAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.GetIssueAsync(issueKey, cancellationToken));

  [McpServerTool(Name = "jira_search_issues")]
  [Description("Busca issues do Jira por JQL. Retorna JSON com uma lista de itens { key, summary, status, issueType, assignee, updated, url }.")]
  public Task<string> SearchIssuesAsync(
    [Description("Consulta JQL (ex.: project = DRHCALCORC AND status = 'In Progress')")] string jql,
    [Description("Quantidade maxima de resultados (1-100; padrao 20)")] int maxResults = 20,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.SearchIssuesAsync(jql, maxResults, cancellationToken));

  [McpServerTool(Name = "jira_create_comment")]
  [Description("Adiciona um comentario a uma issue do Jira. Retorna JSON com { id, created } do comentario criado.")]
  public Task<string> CreateCommentAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    [Description("Texto do comentario")] string body,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.AddCommentAsync(issueKey, body, cancellationToken));

  [McpServerTool(Name = "jira_download_attachments")]
  [Description("Baixa os anexos da issue (imagens, PDFs, planilhas, logs) para a pasta da atividade, data/<projeto>/out/<ISSUE>/anexos/, e devolve o caminho de cada arquivo para leitura e analise. Sem attachmentIds baixa todos; imagesOnly baixa so imagens. Limite de 25 MB por anexo e 100 MB por chamada.")]
  public Task<string> DownloadAttachmentsAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    [Description("Ids dos anexos separados por virgula (veja attachments em jira_get_issue); vazio = todos")] string? attachmentIds = null,
    [Description("Baixa so imagens (padrao false)")] bool imagesOnly = false,
    CancellationToken cancellationToken = default)
    => RunAsync(async () =>
    {
      if (_attachments is null)
        throw new DomainException("Download de anexos so esta disponivel pelo gateway do orquestrador.");

      var issue = await _jira.GetIssueAsync(issueKey, cancellationToken);
      var wanted = (attachmentIds ?? string.Empty)
        .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToHashSet(StringComparer.Ordinal);
      var selected = (issue.Attachments ?? [])
        .Where(a => wanted.Count == 0 || wanted.Contains(a.Id))
        .Where(a => !imagesOnly || IsImage(a))
        .ToList();

      var unknown = wanted.Where(id => selected.All(a => a.Id != id)).ToList();
      var files = new List<object>();
      var skipped = unknown.Select(id => (object)new { id, reason = "anexo nao existe na issue" }).ToList();
      long total = 0;

      foreach (var attachment in selected)
      {
        if (attachment.Size > MaxAttachmentBytes)
        {
          skipped.Add(new { id = attachment.Id, fileName = attachment.FileName, reason = $"maior que {MaxAttachmentBytes / 1024 / 1024} MB" });
          continue;
        }
        if (total + attachment.Size > MaxDownloadBytes)
        {
          skipped.Add(new { id = attachment.Id, fileName = attachment.FileName, reason = $"limite de {MaxDownloadBytes / 1024 / 1024} MB por chamada; peca este anexo em outra chamada" });
          continue;
        }

        var content = await _jira.DownloadAttachmentAsync(attachment, MaxAttachmentBytes, cancellationToken);
        var (relative, absolute) = await _attachments.SaveAsync(
          issue.Key, attachment.Id, attachment.FileName, content.Content, cancellationToken);
        total += content.Content.LongLength;
        files.Add(new
        {
          id = attachment.Id,
          fileName = attachment.FileName,
          mimeType = attachment.MimeType,
          size = content.Content.LongLength,
          isImage = IsImage(attachment),
          path = relative,
          absolutePath = absolute,
        });
      }

      return new
      {
        issueKey = issue.Key,
        downloaded = files.Count,
        files,
        skipped,
        hint = files.Count == 0
          ? "Nenhum anexo baixado."
          : "Leia cada arquivo pelo caminho (imagens e PDFs abrem direto na ferramenta de leitura de arquivo).",
      };
    });

  [McpServerTool(Name = "jira_get_myself")]
  [Description("Usuario do Jira dono da credencial cadastrada. Retorna JSON com { name, displayName, email }.")]
  public Task<string> GetMyselfAsync(CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.GetMyselfAsync(cancellationToken));

  [McpServerTool(Name = "jira_get_worklogs")]
  [Description("Lista os apontamentos de horas de uma issue. Retorna JSON com itens { id, author, authorDisplayName, started, timeSpentSeconds, comment }.")]
  public Task<string> GetWorklogsAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.GetWorklogsAsync(issueKey, cancellationToken));

  [McpServerTool(Name = "jira_create_worklog")]
  [Description("Lanca horas em uma issue. Retorna JSON com o apontamento criado.")]
  public Task<string> AddWorklogAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    [Description("Tempo gasto em segundos (3h = 10800)")] int timeSpentSeconds,
    [Description("Inicio do trabalho em ISO 8601 com fuso (ex.: 2026-05-21T08:00:00-03:00); vazio = agora")] string? started = null,
    [Description("Descricao do que foi feito (texto livre)")] string? comment = null,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.AddWorklogAsync(issueKey, timeSpentSeconds, ParseStarted(started), comment, cancellationToken));

  [McpServerTool(Name = "jira_get_transitions")]
  [Description("Lista as transicoes de status disponiveis para a issue. Retorna JSON com itens { id, name, to }.")]
  public Task<string> GetTransitionsAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.GetTransitionsAsync(issueKey, cancellationToken));

  [McpServerTool(Name = "jira_update_status")]
  [Description("Muda o status da issue executando a transicao informada (id vindo de jira_get_transitions).")]
  public Task<string> TransitionIssueAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    [Description("Id da transicao")] string transitionId,
    CancellationToken cancellationToken = default)
    => RunAsync(async () =>
    {
      await _jira.TransitionAsync(issueKey, transitionId, cancellationToken);
      return new { issueKey = issueKey.Trim().ToUpperInvariant(), transitionId, done = true };
    });

  [McpServerTool(Name = "jira_update_issue")]
  [Description("Atualiza o resumo e/ou a descricao de uma issue existente (Jira Wiki Markup). A descricao informada SUBSTITUI a atual: leia com jira_get_issue antes e preserve o que deve ficar. Retorna JSON com { issueKey, updated, url }.")]
  public Task<string> UpdateIssueAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    [Description("Novo resumo (titulo); vazio = nao altera")] string? summary = null,
    [Description("Nova descricao completa em Jira Wiki Markup; vazio = nao altera")] string? description = null,
    CancellationToken cancellationToken = default)
    => RunAsync(async () =>
    {
      await _jira.UpdateIssueAsync(issueKey, summary, description, cancellationToken);
      var key = issueKey.Trim().ToUpperInvariant();
      return new
      {
        issueKey = key,
        updated = new[] { summary is null ? null : "summary", description is null ? null : "description" }.Where(f => f is not null),
      };
    });

  [McpServerTool(Name = "jira_update_comment")]
  [Description("Substitui o texto de um comentario existente da issue (id em comments de jira_get_issue). Retorna JSON com { issueKey, commentId, done }.")]
  public Task<string> UpdateCommentAsync(
    [Description("Chave da issue no formato PROJETO-123")] string issueKey,
    [Description("Id do comentario")] string commentId,
    [Description("Novo texto do comentario em Jira Wiki Markup")] string body,
    CancellationToken cancellationToken = default)
    => RunAsync(async () =>
    {
      await _jira.UpdateCommentAsync(issueKey, commentId, body, cancellationToken);
      return new { issueKey = issueKey.Trim().ToUpperInvariant(), commentId, done = true };
    });

  [McpServerTool(Name = "jira_create_issue")]
  [Description("Cria uma issue no Jira. Retorna JSON com { key, url }.")]
  public Task<string> CreateIssueAsync(
    [Description("Chave do projeto no Jira (ex.: DRHOPERACAO)")] string projectKey,
    [Description("Nome do tipo da issue (ex.: Story, Task, Bug)")] string issueType,
    [Description("Resumo (titulo) da issue")] string summary,
    [Description("Descricao em Jira Wiki Markup")] string? description = null,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.CreateIssueAsync(projectKey, issueType, summary, description, cancellationToken));

  [McpServerTool(Name = "jira_weekly_report")]
  [Description("Relatorio semanal do usuario: atividades com horas apontadas no periodo, tarefas em andamento e impedimentos, renderizados no template informado. Retorna JSON com { markdown, fileName, user, displayName, periodStart, periodEnd, activities, totalTime, inProgress, impediments }.")]
  public Task<string> WeeklyReportAsync(
    [Description("Inicio do periodo (yyyy-MM-dd); vazio = segunda da semana corrente")] string? start = null,
    [Description("Fim do periodo (yyyy-MM-dd); vazio = sexta da semana corrente")] string? end = null,
    [Description("Nome da lider no cabecalho")] string? leader = null,
    [Description("Conteudo do template.md da skill; vazio = modelo embutido")] string? template = null,
    CancellationToken cancellationToken = default)
    => RunAsync(() => _jira.BuildWeeklyReportAsync(
      ParseDate(start, "start"), ParseDate(end, "end"), leader, template, cancellationToken));

  private static async Task<string> RunAsync<T>(Func<Task<T>> action)
  {
    try
    {
      return JsonSerializer.Serialize(await action(), JsonOptions);
    }
    catch (DomainException ex)
    {
      throw new McpException(ex.Message);
    }
  }

  private static bool IsImage(JiraAttachmentDto attachment)
    => (attachment.MimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ?? false)
       || new[] { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" }
         .Contains(Path.GetExtension(attachment.FileName), StringComparer.OrdinalIgnoreCase);

  private static DateOnly? ParseDate(string? value, string name)
  {
    if (string.IsNullOrWhiteSpace(value))
      return null;

    return DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
      ? date
      : throw new McpException($"'{name}' deve estar no formato yyyy-MM-dd.");
  }

  private static DateTimeOffset? ParseStarted(string? value)
  {
    if (string.IsNullOrWhiteSpace(value))
      return null;

    return DateTimeOffset.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var started)
      ? started
      : throw new McpException("'started' deve estar em ISO 8601 com fuso (ex.: 2026-05-21T08:00:00-03:00).");
  }
}

using System.Net;
using System.Net.Http.Headers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Shared.Reports;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>Cliente REST v2 do Jira Server/DC com a credencial do usuario no banco. Toda chamada
/// leva Bearer + headers de browser (o Jira DC da TOTVS fica atras de WAF/Cloudflare e rejeita 403
/// sem isso).
///
/// <para>Operacao que altera a issue (comentario, horas, transicao, criacao) abre antes uma sessao
/// com <c>GET /myself</c> e repassa o cookie na propria requisicao: sem ela o Jira responde
/// "403 XSRF check failed". O cookie nao fica no handler, que e compartilhado entre usuarios pelo
/// pool do HttpClient: a sessao de uma pessoa nao pode servir a chamada de outra.</para></summary>
public class JiraIssueService : IJiraIssueService
{
  private static readonly Regex IssueKeyRegex = new(@"^[A-Za-z][A-Za-z0-9]+-\d+$", RegexOptions.Compiled);
  private static readonly Regex SprintIdRegex = new(@"\bid=(\d+)", RegexOptions.Compiled);
  private static readonly Regex SprintNameRegex = new(@"name=([^,\]]+)", RegexOptions.Compiled);
  private static readonly Regex SprintStateRegex = new(@"state=([^,\]]+)", RegexOptions.Compiled);

  private readonly IMcpServerRepository _mcpServerRepository;
  private readonly HttpClient _httpClient;
  private readonly IConfiguration _configuration;
  private readonly ISecretProtector _secretProtector;
  private readonly ILogger<JiraIssueService> _logger;
  private readonly ICallerJiraTrackerCredentials? _callerCredentials;

  /// <summary>callerCredentials e OPCIONAL (RIC-196): no API host resolve a
  /// credencial pessoal do usuario logado; em hosts sem usuario (pb-mcp
  /// standalone) fica nulo e vale so o fallback compartilhado.</summary>
  public JiraIssueService(
    IMcpServerRepository mcpServerRepository,
    HttpClient httpClient,
    IConfiguration configuration,
    ISecretProtector secretProtector,
    ILogger<JiraIssueService> logger,
    ICallerJiraTrackerCredentials? callerCredentials = null)
  {
    _mcpServerRepository = mcpServerRepository;
    _httpClient = httpClient;
    _configuration = configuration;
    _secretProtector = secretProtector;
    _logger = logger;
    _callerCredentials = callerCredentials;
  }

  public async Task<JiraIssueDto> GetIssueAsync(string key, CancellationToken ct = default)
  {
    var issueKey = (key ?? string.Empty).Trim().ToUpperInvariant();
    if (!IssueKeyRegex.IsMatch(issueKey))
      throw new DomainException($"Chave de issue invalida: '{key}'. Use o formato PROJETO-123.");

    var session = await OpenAsync(mutating: false, ct);
    var host = session.Host;
    var jiraApiToken = session.Token;
    var body = await SendAsync(
      session, HttpMethod.Get, $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}", null,
      $"consultar a issue '{issueKey}' no Jira", issueKey, ct);

    using var document = JsonDocument.Parse(body);
    var root = document.RootElement;
    var fields = root.TryGetProperty("fields", out var f) ? f : default;

    string summary = fields.ValueKind == JsonValueKind.Object &&
                     fields.TryGetProperty("summary", out var s) ? s.GetString() ?? string.Empty : string.Empty;
    string? description = fields.ValueKind == JsonValueKind.Object &&
                          fields.TryGetProperty("description", out var d) ? ExtractText(d) : null;
    string? status = fields.ValueKind == JsonValueKind.Object &&
                     fields.TryGetProperty("status", out var st) &&
                     st.TryGetProperty("name", out var stn) ? stn.GetString() : null;

    string? sprint = await ResolveSprintAsync(fields, host, jiraApiToken, ct);

    decimal? storyPoints = ResolveStoryPoints(fields);

    return new JiraIssueDto(
      issueKey, summary, description, sprint, status, storyPoints,
      Url: BrowseUrl(host, issueKey),
      IssueType: NameOf(fields, "issuetype"),
      Assignee: DisplayNameOf(fields, "assignee"),
      Priority: NameOf(fields, "priority"),
      Labels: ReadLabels(fields),
      Comments: ReadComments(fields),
      Attachments: ReadAttachments(fields));
  }

  /// <summary>Busca issues por JQL (RIC-190). HTTP 400 e traduzido com as
  /// mensagens de erro do Jira (JQL invalida); demais falhas viram
  /// DomainException com o status HTTP.</summary>
  public async Task<IReadOnlyList<JiraIssueSearchItemDto>> SearchIssuesAsync(
    string jql,
    int maxResults = 20,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(jql))
      throw new DomainException("JQL e obrigatoria para a busca de issues.");

    var session = await OpenAsync(mutating: false, ct);
    var host = session.Host;
    var bounded = Math.Clamp(maxResults, 1, 100);
    var body = await SendAsync(
      session, HttpMethod.Get,
      $"/rest/api/2/search?jql={Uri.EscapeDataString(jql.Trim())}&maxResults={bounded}&fields={SearchFields}",
      null, "buscar issues no Jira", null, ct, badRequestPrefix: "JQL invalida");

    using var document = JsonDocument.Parse(body);
    if (!document.RootElement.TryGetProperty("issues", out var issues) ||
        issues.ValueKind != JsonValueKind.Array)
      return Array.Empty<JiraIssueSearchItemDto>();

    var result = new List<JiraIssueSearchItemDto>();
    foreach (var issue in issues.EnumerateArray())
    {
      var issueKey = issue.TryGetProperty("key", out var k) ? k.GetString() : null;
      if (string.IsNullOrWhiteSpace(issueKey)) continue;

      var fields = issue.TryGetProperty("fields", out var f) ? f : default;
      var summary = fields.ValueKind == JsonValueKind.Object &&
                    fields.TryGetProperty("summary", out var s) ? s.GetString() ?? string.Empty : string.Empty;
      var status = fields.ValueKind == JsonValueKind.Object &&
                   fields.TryGetProperty("status", out var st) &&
                   st.TryGetProperty("name", out var stn) ? stn.GetString() : null;

      result.Add(new JiraIssueSearchItemDto(
        issueKey, summary, status,
        IssueType: NameOf(fields, "issuetype"),
        Assignee: DisplayNameOf(fields, "assignee"),
        Updated: StringOf(fields, "updated"),
        Url: BrowseUrl(host, issueKey)));
    }

    return result;
  }

  /// <summary>Comenta em uma issue (RIC-190). POST com os mesmos headers
  /// anti-WAF do GET (Bearer + X-Atlassian-Token + Origin/Referer).</summary>
  public async Task<JiraCommentDto> AddCommentAsync(string key, string body, CancellationToken ct = default)
  {
    var issueKey = (key ?? string.Empty).Trim().ToUpperInvariant();
    if (!IssueKeyRegex.IsMatch(issueKey))
      throw new DomainException($"Chave de issue invalida: '{key}'. Use o formato PROJETO-123.");

    if (string.IsNullOrWhiteSpace(body))
      throw new DomainException("O corpo do comentario e obrigatorio.");

    var session = await OpenAsync(mutating: true, ct);
    var responseBody = await SendAsync(
      session, HttpMethod.Post, $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/comment",
      new { body = body.Trim() }, $"comentar na issue '{issueKey}'", issueKey, ct);

    using var document = JsonDocument.Parse(responseBody);
    var root = document.RootElement;
    var commentId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? string.Empty : string.Empty;
    var created = root.TryGetProperty("created", out var createdEl) ? createdEl.GetString() : null;

    return new JiraCommentDto(commentId, created);
  }

  public async Task<JiraAttachmentContent> DownloadAttachmentAsync(
    JiraAttachmentDto attachment, long maxBytes, CancellationToken ct = default)
  {
    if (!AttachmentIdRegex.IsMatch(attachment.Id ?? string.Empty))
      throw new DomainException($"Id de anexo invalido: '{attachment.Id}'.");
    if (attachment.Size > maxBytes)
      throw new DomainException(
        $"O anexo '{attachment.FileName}' tem {attachment.Size / 1024 / 1024} MB e passa do limite de {maxBytes / 1024 / 1024} MB.");

    var session = await OpenAsync(mutating: false, ct);
    var uri = $"{session.Host}/secure/attachment/{attachment.Id}/{Uri.EscapeDataString(attachment.FileName)}";
    using var request = new HttpRequestMessage(HttpMethod.Get, uri);
    AddJiraHeaders(request, session.Token, session.Host);
    request.Headers.Accept.Clear();
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));

    using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    if (response.StatusCode == HttpStatusCode.NotFound)
      throw new DomainException($"Anexo '{attachment.FileName}' nao encontrado no Jira.");
    if (!response.IsSuccessStatusCode)
    {
      _logger.LogWarning("Falha ao baixar o anexo {AttachmentId}. Status: {StatusCode}", attachment.Id, response.StatusCode);
      throw new DomainException($"Nao foi possivel baixar o anexo '{attachment.FileName}' (HTTP {(int)response.StatusCode}).");
    }

    await using var stream = await response.Content.ReadAsStreamAsync(ct);
    using var buffer = new MemoryStream();
    var chunk = new byte[81920];
    int read;
    while ((read = await stream.ReadAsync(chunk, ct)) > 0)
    {
      if (buffer.Length + read > maxBytes)
        throw new DomainException(
          $"O anexo '{attachment.FileName}' passou do limite de {maxBytes / 1024 / 1024} MB durante o download.");
      buffer.Write(chunk, 0, read);
    }

    return new JiraAttachmentContent(attachment, buffer.ToArray());
  }

  public async Task<JiraUserDto> GetMyselfAsync(CancellationToken ct = default)
  {
    var session = await OpenAsync(mutating: false, ct);
    var me = await GetJsonAsync(session, "/rest/api/2/myself", "identificar o usuario no Jira", ct);
    var name = StringOf(me, "name") ?? string.Empty;
    return new JiraUserDto(name, StringOf(me, "displayName") ?? name, StringOf(me, "emailAddress"));
  }

  public async Task<IReadOnlyList<JiraWorklogDto>> GetWorklogsAsync(string key, CancellationToken ct = default)
  {
    var issueKey = NormalizeKey(key);
    var session = await OpenAsync(mutating: false, ct);
    var body = await SendAsync(
      session, HttpMethod.Get, $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/worklog", null,
      $"ler as horas da issue '{issueKey}'", issueKey, ct);

    using var document = JsonDocument.Parse(body);
    if (!document.RootElement.TryGetProperty("worklogs", out var worklogs) || worklogs.ValueKind != JsonValueKind.Array)
      return Array.Empty<JiraWorklogDto>();

    return worklogs.EnumerateArray().Select(ReadWorklog).ToList();
  }

  public async Task<JiraWorklogDto> AddWorklogAsync(
    string key,
    int timeSpentSeconds,
    DateTimeOffset? started,
    string? comment,
    CancellationToken ct = default)
  {
    var issueKey = NormalizeKey(key);
    if (timeSpentSeconds <= 0)
      throw new DomainException("Informe o tempo em segundos, maior que zero.");

    var session = await OpenAsync(mutating: true, ct);
    var body = await SendAsync(
      session, HttpMethod.Post, $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/worklog",
      new
      {
        comment = comment?.Trim() ?? string.Empty,
        started = FormatStarted(started ?? DateTimeOffset.UtcNow.ToOffset(BrtOffset)),
        timeSpentSeconds
      },
      $"lancar horas na issue '{issueKey}'", issueKey, ct);

    using var document = JsonDocument.Parse(body);
    return ReadWorklog(document.RootElement);
  }

  public async Task<IReadOnlyList<JiraTransitionDto>> GetTransitionsAsync(string key, CancellationToken ct = default)
  {
    var issueKey = NormalizeKey(key);
    var session = await OpenAsync(mutating: false, ct);
    var body = await SendAsync(
      session, HttpMethod.Get, $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/transitions", null,
      $"ler as transicoes da issue '{issueKey}'", issueKey, ct);

    using var document = JsonDocument.Parse(body);
    if (!document.RootElement.TryGetProperty("transitions", out var transitions)
        || transitions.ValueKind != JsonValueKind.Array)
      return Array.Empty<JiraTransitionDto>();

    return transitions.EnumerateArray()
      .Select(t => new JiraTransitionDto(
        StringOf(t, "id") ?? string.Empty,
        StringOf(t, "name") ?? string.Empty,
        NameOf(t, "to")))
      .Where(t => t.Id.Length > 0)
      .ToList();
  }

  public async Task TransitionAsync(string key, string transitionId, CancellationToken ct = default)
  {
    var issueKey = NormalizeKey(key);
    if (string.IsNullOrWhiteSpace(transitionId))
      throw new DomainException("Informe o id da transicao (veja jira_get_transitions).");

    var session = await OpenAsync(mutating: true, ct);
    await SendAsync(
      session, HttpMethod.Post, $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/transitions",
      new { transition = new { id = transitionId.Trim() } },
      $"mudar o status da issue '{issueKey}'", issueKey, ct);
  }

  public async Task UpdateIssueAsync(string key, string? summary, string? description, CancellationToken ct = default)
  {
    var issueKey = NormalizeKey(key);
    var fields = new Dictionary<string, string>(StringComparer.Ordinal);
    if (!string.IsNullOrWhiteSpace(summary)) fields["summary"] = summary.Trim();
    if (description is not null) fields["description"] = description.Trim();
    if (fields.Count == 0)
      throw new DomainException("Informe ao menos o resumo ou a descricao a atualizar.");

    var session = await OpenAsync(mutating: true, ct);
    await SendAsync(
      session, HttpMethod.Put, $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}",
      new { fields }, $"atualizar a issue '{issueKey}'", issueKey, ct);
  }

  public async Task UpdateCommentAsync(string key, string commentId, string body, CancellationToken ct = default)
  {
    var issueKey = NormalizeKey(key);
    if (string.IsNullOrWhiteSpace(commentId))
      throw new DomainException("Informe o id do comentario (veja comments em jira_get_issue).");
    if (string.IsNullOrWhiteSpace(body))
      throw new DomainException("O corpo do comentario e obrigatorio.");

    var session = await OpenAsync(mutating: true, ct);
    await SendAsync(
      session, HttpMethod.Put,
      $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/comment/{Uri.EscapeDataString(commentId.Trim())}",
      new { body = body.Trim() }, $"editar o comentario {commentId.Trim()} da issue '{issueKey}'", issueKey, ct);
  }

  public async Task<JiraCreatedIssueDto> CreateIssueAsync(
    string projectKey,
    string issueType,
    string summary,
    string? description,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(projectKey) || string.IsNullOrWhiteSpace(issueType) || string.IsNullOrWhiteSpace(summary))
      throw new DomainException("Projeto, tipo e resumo sao obrigatorios para criar a issue.");

    var session = await OpenAsync(mutating: true, ct);
    var body = await SendAsync(
      session, HttpMethod.Post, "/rest/api/2/issue",
      new
      {
        fields = new
        {
          project = new { key = projectKey.Trim().ToUpperInvariant() },
          summary = summary.Trim(),
          description = description?.Trim() ?? string.Empty,
          issuetype = new { name = issueType.Trim() },
        }
      },
      "criar a issue no Jira", null, ct);

    using var document = JsonDocument.Parse(body);
    var createdKey = StringOf(document.RootElement, "key") ?? string.Empty;
    return new JiraCreatedIssueDto(createdKey, BrowseUrl(session.Host, createdKey));
  }

  /// <summary>Porta do coletor que rodava no <c>ma-hooks weekly_report</c> com a credencial do
  /// ambiente: mesmas JQLs, mesma soma de horas e o mesmo renderizador, agora com a credencial do
  /// banco.</summary>
  public async Task<JiraWeeklyReportDto> BuildWeeklyReportAsync(
    DateOnly? start,
    DateOnly? end,
    string? leader,
    string? template,
    CancellationToken ct = default)
  {
    var session = await OpenAsync(mutating: false, ct);
    var me = await GetJsonAsync(session, "/rest/api/2/myself", "identificar o usuario no Jira", ct);
    var user = StringOf(me, "name");
    if (string.IsNullOrEmpty(user))
      throw new DomainException("O Jira nao devolveu o usuario da credencial (/rest/api/2/myself).");
    var display = StringOf(me, "displayName") ?? user;

    DateTime inicio, fim;
    int semanaIso;
    if (start is { } from && end is { } to)
    {
      if (to < from)
        throw new DomainException("A data final do relatorio e anterior a inicial.");
      inicio = from.ToDateTime(TimeOnly.MinValue);
      fim = to.ToDateTime(new TimeOnly(23, 59, 59));
      semanaIso = ISOWeek.GetWeekOfYear(inicio);
    }
    else
    {
      var week = WeeklyReportRenderer.WeekRangeBrt(DateTimeOffset.UtcNow);
      (inicio, fim, semanaIso) = (week.Inicio, week.Fim, week.SemanaIso);
    }

    var inicioStr = inicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    var fimStr = fim.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    var atividades = await SearchRawAsync(session,
      $"(worklogAuthor = \"{user}\" AND worklogDate >= \"{inicioStr}\" AND worklogDate <= \"{fimStr}\") "
      + $"OR (assignee = \"{user}\" AND updated >= \"{inicioStr}\" AND updated <= \"{fimStr}\") "
      + "ORDER BY updated DESC",
      "summary,status,issuetype,priority,assignee,updated,labels", ct);

    var totalSeconds = 0;
    var scored = new List<WeeklyReportRenderer.ScoredIssue>(atividades.Count);
    foreach (var issue in atividades)
    {
      var issueKey = issue["key"]?.GetValue<string>() ?? string.Empty;
      var worklogs = await GetNodeAsync(session,
        $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/worklog", $"ler as horas da issue '{issueKey}'", ct);
      var seconds = WeeklyReportRenderer.SumWorklogSeconds(
        worklogs?["worklogs"] as JsonArray ?? new JsonArray(), user, inicio, fim);
      totalSeconds += seconds;
      scored.Add(new WeeklyReportRenderer.ScoredIssue(issue, seconds));
    }
    var enriched = scored.OrderByDescending(x => x.Seconds).ToList();

    var emAndamento = await SearchRawAsync(session,
      "assignee = currentUser() AND statusCategory = \"In Progress\" "
      + "AND resolution = Unresolved ORDER BY priority DESC, updated DESC",
      "summary,status,priority,updated", ct);

    var impedimentos = await SearchRawAsync(session,
      "assignee = currentUser() "
      + "AND (labels in (\"impedimento\",\"blocked\",\"impediment\") OR flagged is not EMPTY) "
      + "AND resolution = Unresolved",
      "summary,status,priority,labels", ct);

    var markdown = WeeklyReportRenderer.RenderReport(
      string.IsNullOrWhiteSpace(template) ? WeeklyReportRenderer.DefaultTemplate : template,
      inicio, fim, user, display, leader ?? string.Empty, session.Host,
      enriched, emAndamento, impedimentos, totalSeconds,
      DateTimeOffset.UtcNow.ToOffset(BrtOffset).DateTime);

    return new JiraWeeklyReportDto(
      markdown,
      $"{inicio.Year}-W{semanaIso:D2}-{user}.md",
      user,
      display,
      inicioStr,
      fimStr,
      enriched.Count,
      WeeklyReportRenderer.FormatSeconds(totalSeconds),
      emAndamento.Count,
      impedimentos.Count);
  }

  private static readonly TimeSpan BrtOffset = TimeSpan.FromHours(-3);

  private const string SearchFields = "summary,status,issuetype,assignee,updated";

  private const int WeeklyMaxResults = 100;

  /// <summary>Credencial resolvida e, para operacao que altera a issue, o cookie da sessao aberta
  /// com <c>GET /myself</c>.</summary>
  private sealed record JiraSession(string Host, string Token, string? Cookie);

  private async Task<JiraSession> OpenAsync(bool mutating, CancellationToken ct)
  {
    var (host, token) = await ResolveCredentialsAsync(ct);
    if (!mutating)
      return new JiraSession(host, token, null);

    using var request = new HttpRequestMessage(HttpMethod.Get, $"{host}/rest/api/2/myself");
    AddJiraHeaders(request, token, host);
    using var response = await _httpClient.SendAsync(request, ct);
    if (response.StatusCode == HttpStatusCode.Unauthorized)
      throw new DomainException(
        "O Jira recusou a sua credencial (HTTP 401). Renove o PAT em Configuracao pessoal > Integracoes.");

    return new JiraSession(host, token, SessionCookie(response));
  }

  /// <summary>Junta os pares nome=valor dos <c>Set-Cookie</c> (sem atributos) num cabecalho
  /// <c>Cookie</c>.</summary>
  internal static string? SessionCookie(HttpResponseMessage response)
  {
    if (!response.Headers.TryGetValues("Set-Cookie", out var values))
      return null;

    var pairs = values
      .Select(v => v.Split(';', 2)[0].Trim())
      .Where(p => p.Contains('=', StringComparison.Ordinal))
      .ToList();
    return pairs.Count == 0 ? null : string.Join("; ", pairs);
  }

  /// <summary>Envia a requisicao e devolve o corpo. 404 com <paramref name="issueKey"/> vira "issue
  /// nao encontrada"; 400 traz as mensagens do Jira; demais falhas viram
  /// <see cref="DomainException"/> com o status HTTP.</summary>
  private async Task<string> SendAsync(
    JiraSession session,
    HttpMethod method,
    string pathAndQuery,
    object? payload,
    string action,
    string? issueKey,
    CancellationToken ct,
    string? badRequestPrefix = null)
  {
    using var request = new HttpRequestMessage(method, session.Host + pathAndQuery);
    AddJiraHeaders(request, session.Token, session.Host);
    if (session.Cookie is not null)
      request.Headers.TryAddWithoutValidation("Cookie", session.Cookie);
    if (payload is not null)
      request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

    using var response = await _httpClient.SendAsync(request, ct);
    var body = await response.Content.ReadAsStringAsync(ct);

    if (response.StatusCode == HttpStatusCode.NotFound && issueKey is not null)
      throw new DomainException($"Issue '{issueKey}' nao encontrada no Jira.");

    if (response.StatusCode == HttpStatusCode.BadRequest)
      throw new DomainException($"{badRequestPrefix ?? $"O Jira recusou {action}"}: {ExtractErrorMessages(body)}");

    if (!response.IsSuccessStatusCode)
    {
      _logger.LogWarning(
        "Falha ao {Action}. Status: {StatusCode}. Body: {Body}", action, response.StatusCode, body);
      throw new DomainException($"Nao foi possivel {action} (HTTP {(int)response.StatusCode}).");
    }

    return body;
  }

  private async Task<JsonElement> GetJsonAsync(JiraSession session, string path, string action, CancellationToken ct)
  {
    var body = await SendAsync(session, HttpMethod.Get, path, null, action, null, ct);
    using var document = JsonDocument.Parse(body);
    return document.RootElement.Clone();
  }

  private async Task<JsonObject?> GetNodeAsync(JiraSession session, string path, string action, CancellationToken ct)
    => JsonNode.Parse(await SendAsync(session, HttpMethod.Get, path, null, action, null, ct)) as JsonObject;

  /// <summary>Busca por GET com query string: POST em <c>/search</c> responde 403 XSRF nesta
  /// instalacao.</summary>
  private async Task<List<JsonObject>> SearchRawAsync(JiraSession session, string jql, string fields, CancellationToken ct)
  {
    var result = await GetNodeAsync(session,
      $"/rest/api/2/search?jql={Uri.EscapeDataString(jql)}&maxResults={WeeklyMaxResults}&fields={Uri.EscapeDataString(fields)}",
      "buscar issues no Jira", ct);
    return (result?["issues"] as JsonArray ?? new JsonArray()).OfType<JsonObject>().ToList();
  }

  private static string NormalizeKey(string? key)
  {
    var issueKey = (key ?? string.Empty).Trim().ToUpperInvariant();
    if (!IssueKeyRegex.IsMatch(issueKey))
      throw new DomainException($"Chave de issue invalida: '{key}'. Use o formato PROJETO-123.");
    return issueKey;
  }

  private static string BrowseUrl(string host, string issueKey) => $"{host}/browse/{issueKey}";

  /// <summary>Formato que o Jira DC aceita em <c>started</c>: <c>2026-05-21T08:00:00.000-0300</c>.</summary>
  internal static string FormatStarted(DateTimeOffset started)
  {
    var offset = started.Offset;
    var sign = offset < TimeSpan.Zero ? "-" : "+";
    return started.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture)
      + sign + offset.Duration().ToString("hhmm", CultureInfo.InvariantCulture);
  }

  private static JiraWorklogDto ReadWorklog(JsonElement worklog)
  {
    var seconds = worklog.TryGetProperty("timeSpentSeconds", out var t) && t.TryGetInt32(out var v) ? v : 0;
    return new JiraWorklogDto(
      StringOf(worklog, "id") ?? string.Empty,
      worklog.TryGetProperty("author", out var author) ? StringOf(author, "name") : null,
      DisplayNameOf(worklog, "author"),
      StringOf(worklog, "started"),
      seconds,
      worklog.TryGetProperty("comment", out var c) ? ExtractText(c) : null);
  }

  private static readonly Regex AttachmentIdRegex = new(@"^\d{1,19}$", RegexOptions.Compiled);

  internal static IReadOnlyList<JiraAttachmentDto>? ReadAttachments(JsonElement fields)
  {
    if (fields.ValueKind != JsonValueKind.Object || !fields.TryGetProperty("attachment", out var attachments)
        || attachments.ValueKind != JsonValueKind.Array)
      return null;

    return attachments.EnumerateArray()
      .Select(a => new JiraAttachmentDto(
        StringOf(a, "id") ?? string.Empty,
        StringOf(a, "filename") ?? string.Empty,
        StringOf(a, "mimeType"),
        a.TryGetProperty("size", out var size) && size.TryGetInt64(out var bytes) ? bytes : 0,
        StringOf(a, "created"),
        DisplayNameOf(a, "author")))
      .Where(a => a.Id.Length > 0 && a.FileName.Length > 0)
      .ToList();
  }

  private static IReadOnlyList<string>? ReadLabels(JsonElement fields)
  {
    if (fields.ValueKind != JsonValueKind.Object || !fields.TryGetProperty("labels", out var labels)
        || labels.ValueKind != JsonValueKind.Array)
      return null;

    return labels.EnumerateArray()
      .Where(l => l.ValueKind == JsonValueKind.String)
      .Select(l => l.GetString()!)
      .ToList();
  }

  private static IReadOnlyList<JiraIssueCommentDto>? ReadComments(JsonElement fields)
  {
    if (fields.ValueKind != JsonValueKind.Object || !fields.TryGetProperty("comment", out var comment)
        || comment.ValueKind != JsonValueKind.Object || !comment.TryGetProperty("comments", out var comments)
        || comments.ValueKind != JsonValueKind.Array)
      return null;

    return comments.EnumerateArray()
      .Select(c => new JiraIssueCommentDto(
        StringOf(c, "id") ?? string.Empty,
        DisplayNameOf(c, "author"),
        StringOf(c, "created"),
        (c.TryGetProperty("body", out var b) ? ExtractText(b) : null) ?? string.Empty,
        StringOf(c, "updated")))
      .ToList();
  }

  private static string? StringOf(JsonElement element, string property)
    => element.ValueKind == JsonValueKind.Object
       && element.TryGetProperty(property, out var value)
       && value.ValueKind == JsonValueKind.String
      ? value.GetString()
      : null;

  /// <summary><c>element.property.name</c> (status, tipo, prioridade, destino da transicao).</summary>
  private static string? NameOf(JsonElement element, string property)
    => element.ValueKind == JsonValueKind.Object
       && element.TryGetProperty(property, out var value)
      ? StringOf(value, "name")
      : null;

  /// <summary><c>element.property.displayName</c> (responsavel, autor).</summary>
  private static string? DisplayNameOf(JsonElement element, string property)
    => element.ValueKind == JsonValueKind.Object
       && element.TryGetProperty(property, out var value)
      ? StringOf(value, "displayName") ?? StringOf(value, "name")
      : null;

  /// <summary>
  /// Credencial do Jira: a do USUARIO, e so ela.
  ///
  /// <para>Ate 07/08 havia um segundo caminho — o registro <c>jira</c> do catalogo MCP, com
  /// <c>serverUrl</c> e uma <c>apiKey</c> compartilhada. Quem nao tivesse cadastro pessoal
  /// passava a agir com a credencial de outra pessoa: o comentario no Jira saia com autoria
  /// errada e a trilha de quem de fato agiu se perdia. Credencial de integracao identifica UMA
  /// pessoa perante o servico externo, entao nao existe "a compartilhada".</para>
  ///
  /// <para>Sem credencial pessoal, falha dizendo onde cadastrar — em vez de seguir com a de
  /// outrem.</para>
  /// </summary>
  private async Task<(string Host, string Token)> ResolveCredentialsAsync(CancellationToken ct)
  {
    var personal = _callerCredentials is null
      ? null
      : await _callerCredentials.GetForCurrentUserAsync(ct);

    if (personal is null || string.IsNullOrWhiteSpace(personal.Host) || string.IsNullOrWhiteSpace(personal.Token))
      throw new DomainException(
        "Integracao com o Jira nao configurada para o seu usuario. Cadastre host e PAT em "
        + "Configuracao pessoal > Integracoes. Nao existe credencial compartilhada: o acesso ao "
        + "Jira e sempre com a sua identidade.");

    return (personal.Host.TrimEnd('/'), personal.Token);
  }

  /// <summary>Extrai errorMessages de um corpo de erro do Jira; devolve o corpo
  /// cru truncado quando o JSON nao segue o formato esperado.</summary>
  private static string ExtractErrorMessages(string body)
  {
    try
    {
      using var doc = JsonDocument.Parse(body);
      if (doc.RootElement.TryGetProperty("errorMessages", out var arr) &&
          arr.ValueKind == JsonValueKind.Array)
      {
        var messages = new List<string>();
        foreach (var element in arr.EnumerateArray())
        {
          var message = element.GetString();
          if (!string.IsNullOrWhiteSpace(message))
            messages.Add(message);
        }

        if (messages.Count > 0)
          return string.Join("; ", messages);
      }
    }
    catch (JsonException)
    {
    }

    return body.Length > 300 ? body[..300] : body;
  }

  /// <summary>Candidatos a campo de story points, em ordem de preferencia.
  /// <c>customfield_10006</c> e o campo "Story Points" do Jira da TOTVS, confirmado
  /// em /rest/api/2/field; os demais cobrem outras instancias. Os antigos padroes
  /// 10026/10004/10016/10002 nao existem ou vem sempre vazios naquela instancia,
  /// o que zerava a estimativa de toda atividade importada do Jira.</summary>
  internal static readonly string[] StoryPointsFieldCandidates =
  [
    "customfield_10006",
    "customfield_17304",
    "customfield_10026",
    "customfield_10016",
  ];

  /// <summary>O Jira DC nao expoe story points num campo padrao — fica em um
  /// customfield que varia por instancia. Permitimos override via
  /// Jira:StoryPointsField no appsettings; sem ele, varre
  /// <see cref="StoryPointsFieldCandidates"/> e devolve o primeiro com valor.</summary>
  private decimal? ResolveStoryPoints(JsonElement fields)
  {
    if (fields.ValueKind != JsonValueKind.Object) return null;

    var configured = _configuration["Jira:StoryPointsField"];
    var candidates = !string.IsNullOrWhiteSpace(configured)
      ? [configured.Trim()]
      : StoryPointsFieldCandidates;

    foreach (var name in candidates)
    {
      if (!fields.TryGetProperty(name, out var el)) continue;
      if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var v)) return v;
      if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var sv)) return sv;
    }
    return null;
  }

  private void AddJiraHeaders(HttpRequestMessage request, string token, string host)
  {
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    request.Headers.UserAgent.ParseAdd(
      "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
    request.Headers.TryAddWithoutValidation("X-Atlassian-Token", "no-check");
    request.Headers.TryAddWithoutValidation("Origin", host);
    request.Headers.TryAddWithoutValidation("Referer", $"{host}/");
  }

  private sealed record SprintCandidate(int? Id, string? Name, string? State, bool Lossy);

  /// <summary>Resolve o nome da sprint. O customfield de sprint pode vir como objeto
  /// (Jira Cloud, nome correto) ou como string "greenhopper toString" (Jira DC), cujo
  /// nome chega TRUNCADO pela serializacao. Quando temos o id, buscamos o nome
  /// autoritativo na Agile API (/rest/agile/1.0/sprint/{id}).</summary>
  private async Task<string?> ResolveSprintAsync(JsonElement fields, string host, string token, CancellationToken ct)
  {
    var candidates = CollectSprintCandidates(fields);
    if (candidates.Count == 0) return null;

    var chosen = candidates.LastOrDefault(c => string.Equals(c.State, "ACTIVE", StringComparison.OrdinalIgnoreCase))
                 ?? candidates[^1];

    if (chosen.Id is int id && (chosen.Lossy || string.IsNullOrWhiteSpace(chosen.Name)))
    {
      var proper = await FetchAgileSprintNameAsync(host, token, id, ct);
      if (!string.IsNullOrWhiteSpace(proper)) return proper;
    }

    return string.IsNullOrWhiteSpace(chosen.Name) ? null : chosen.Name;
  }

  private static List<SprintCandidate> CollectSprintCandidates(JsonElement fields)
  {
    var result = new List<SprintCandidate>();
    if (fields.ValueKind != JsonValueKind.Object) return result;

    foreach (var prop in fields.EnumerateObject())
    {
      if (!prop.Name.StartsWith("customfield_", StringComparison.Ordinal)) continue;
      if (prop.Value.ValueKind != JsonValueKind.Array) continue;

      foreach (var el in prop.Value.EnumerateArray())
      {
        if (el.ValueKind == JsonValueKind.Object)
        {
          var looksLikeSprint = el.TryGetProperty("state", out _)
            || el.TryGetProperty("boardId", out _)
            || el.TryGetProperty("rapidViewId", out _)
            || el.TryGetProperty("startDate", out _);
          if (!looksLikeSprint) continue;

          int? oid = el.TryGetProperty("id", out var idEl) && idEl.TryGetInt32(out var iv) ? iv : null;
          string? oname = el.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
          string? ostate = el.TryGetProperty("state", out var sEl) ? sEl.GetString() : null;
          if (oid != null || !string.IsNullOrWhiteSpace(oname))
            result.Add(new SprintCandidate(oid, oname, ostate, Lossy: false));
        }
        else if (el.ValueKind == JsonValueKind.String)
        {
          var str = el.GetString();
          if (string.IsNullOrEmpty(str) || str.IndexOf("name=", StringComparison.Ordinal) < 0) continue;

          int? sid = SprintIdRegex.Match(str) is { Success: true } mi && int.TryParse(mi.Groups[1].Value, out var pv) ? pv : null;
          var mn = SprintNameRegex.Match(str);
          var ms = SprintStateRegex.Match(str);
          var sname = mn.Success ? mn.Groups[1].Value.Trim() : null;
          var sstate = ms.Success ? ms.Groups[1].Value.Trim() : null;
          result.Add(new SprintCandidate(sid, sname, sstate, Lossy: true));
        }
      }
    }

    return result;
  }

  private async Task<string?> FetchAgileSprintNameAsync(string host, string token, int id, CancellationToken ct)
  {
    try
    {
      var uri = $"{host}/rest/agile/1.0/sprint/{id}";
      using var req = new HttpRequestMessage(HttpMethod.Get, uri);
      AddJiraHeaders(req, token, host);
      using var resp = await _httpClient.SendAsync(req, ct);
      if (!resp.IsSuccessStatusCode)
      {
        _logger.LogDebug("Agile sprint {Id} respondeu {Status}.", id, resp.StatusCode);
        return null;
      }
      var b = await resp.Content.ReadAsStringAsync(ct);
      using var doc = JsonDocument.Parse(b);
      return doc.RootElement.TryGetProperty("name", out var n) ? n.GetString() : null;
    }
    catch (Exception ex)
    {
      _logger.LogDebug(ex, "Falha ao resolver nome da sprint {Id} via Agile API.", id);
      return null;
    }
  }

  private static string? ExtractText(JsonElement element)
  {
    return element.ValueKind switch
    {
      JsonValueKind.String => element.GetString(),
      JsonValueKind.Object => ExtractFromObject(element),
      JsonValueKind.Array => string.Join(" ", element.EnumerateArray()
        .Select(ExtractText)
        .Where(static text => !string.IsNullOrWhiteSpace(text))),
      _ => null
    };
  }

  private static string? ExtractFromObject(JsonElement element)
  {
    if (element.TryGetProperty("content", out var contentElement))
      return ExtractText(contentElement);

    if (element.TryGetProperty("text", out var textElement))
      return textElement.GetString();

    var collected = new List<string>();
    foreach (var property in element.EnumerateObject())
    {
      var value = ExtractText(property.Value);
      if (!string.IsNullOrWhiteSpace(value))
        collected.Add(value);
    }

    return collected.Count > 0 ? string.Join(" ", collected) : null;
  }
}

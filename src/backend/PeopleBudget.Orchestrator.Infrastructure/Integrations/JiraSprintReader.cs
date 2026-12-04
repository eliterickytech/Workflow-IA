using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Le o board do Jira para o Painel Jira. Leitura ao vivo com o tracker do usuario.
/// No escopo do time, sub-tarefas ficam fora dos totais. No escopo pessoal, elas
/// comprovam conclusoes de desenvolvimento; o resultado deduplica cada entrega.
/// </summary>
public sealed partial class JiraSprintReader : IJiraSprintReader
{
  private const string SprintField = "customfield_10005";
  private const int PageSize = 100;
  private const int MaxIssues = 500;

  private const int ChangelogBatchSize = 50;

  private static readonly string[] BaseFields =
  [
    "summary", "issuetype", "status", "assignee", "labels", "issuelinks", "created",
    "statuscategorychangedate", SprintField,
  ];

  private readonly JiraUserClientFactory _factory;
  private readonly IConfiguration _configuration;
  private readonly ILogger<JiraSprintReader> _logger;

  public JiraSprintReader(
    JiraUserClientFactory factory, IConfiguration configuration, ILogger<JiraSprintReader> logger)
  {
    _factory = factory;
    _configuration = configuration;
    _logger = logger;
  }

  public async Task<JiraSprintReadResult> GetSprintSnapshotAsync(
    string userId, JiraSprintQuery query, CancellationToken ct = default)
  {
    using var client = await _factory.CreateAsync(userId, query.ProjectKey, ct);
    if (client is null)
    {
      return JiraSprintReadResult.Fail(
        EJiraSprintReadError.NotConfigured, "Tracker Jira nao configurado para o usuario.");
    }

    if (query.OnlyMine)
      return await GetCompletedDevelopmentAsync(client, query, ct);

    var filterIds = await ResolveBoardFiltersAsync(client, query.BoardIds, ct);
    if (query.BoardIds is { Count: > 0 } && filterIds.Count == 0)
    {
      return JiraSprintReadResult.Fail(
        EJiraSprintReadError.RequestFailed, "Nao foi possivel ler o filtro dos boards do time no Jira.");
    }

    var jql = BuildJql(query, filterIds);
    var developerField = await ResolveDeveloperFieldAsync(client, ct);
    var fields = string.Join(",", BaseFields.Concat(StoryPointsFields())
      .Concat(developerField is null ? [] : [developerField]));

    var issues = new List<JiraBoardIssue>();
    var subTasksExcluded = 0;
    var withoutEstimate = 0;
    var truncated = false;
    var startAt = 0;

    while (true)
    {
      var url = $"{client.Host}/rest/api/2/search"
        + $"?jql={Uri.EscapeDataString(jql)}"
        + $"&startAt={startAt}&maxResults={PageSize}&fields={Uri.EscapeDataString(fields)}";

      using var response = await client.Http.GetAsync(url, ct);
      if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
      {
        return JiraSprintReadResult.Fail(
          EJiraSprintReadError.Unauthorized, "Jira recusou a credencial do usuario.");
      }

      if (!response.IsSuccessStatusCode)
      {
        _logger.LogWarning(
          "JiraSprintReader: busca do board -> HTTP {Status}.", (int)response.StatusCode);
        return JiraSprintReadResult.Fail(
          EJiraSprintReadError.RequestFailed,
          $"O Jira respondeu {(int)response.StatusCode} ao consultar a sprint.");
      }

      var raw = await response.Content.ReadAsStringAsync(ct);
      if (JsonNode.Parse(raw) is not JsonObject body) break;

      var total = body["total"]?.GetValue<int>() ?? 0;
      if (body["issues"] is not JsonArray page || page.Count == 0) break;

      foreach (var node in page.OfType<JsonObject>())
      {
        var issue = ParseIssue(node, developerField);
        if (issue is null) continue;
        if (!issue.HasEstimate) withoutEstimate++;
        issues.Add(issue);
      }

      startAt += page.Count;
      if (startAt >= total) break;
      if (!query.OnlyMine && startAt >= MaxIssues)
      {
        truncated = true;
        _logger.LogWarning(
          "JiraSprintReader: teto de {Max} issues atingido; resultado truncado.", MaxIssues);
        break;
      }
    }

    var sprint = await ResolveSprintAsync(client, query, ct);

    return JiraSprintReadResult.Ok(
      new JiraSprintSnapshot(sprint, issues, subTasksExcluded, withoutEstimate, truncated, client.Host));
  }

  /// <summary>
  /// Historico das issues, lido do changelog do Jira: quem tinha a issue antes e se ela
  /// entrou na sprint depois que a sprint ja tinha comecado.
  ///
  /// <para>Fica fora do carregamento do painel de proposito: <c>expand=changelog</c> traz o
  /// historico INTEIRO de cada issue — toda transicao, todo campo — porque o Jira nao aceita
  /// filtrar o expand por campo. Numa sprint grande isso multiplica o payload, e o painel e
  /// lido ao vivo a cada abertura de tela. As duas informacoes saem da MESMA leitura.</para>
  /// </summary>
  public async Task<IReadOnlyDictionary<string, JiraIssueHistory>> GetIssueHistoryAsync(
    string userId, string projectKey, IReadOnlyCollection<string> issueKeys,
    CancellationToken ct = default)
  {
    var result = new Dictionary<string, JiraIssueHistory>(StringComparer.OrdinalIgnoreCase);
    if (issueKeys.Count == 0) return result;

    using var client = await _factory.CreateAsync(userId, projectKey, ct);
    if (client is null) return result;

    var issuesByKey = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
    foreach (var batch in issueKeys.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(ChangelogBatchSize))
    {
      var jql = $"key in ({string.Join(",", batch)})";
      var url = $"{client.Host}/rest/api/2/search"
        + $"?jql={Uri.EscapeDataString(jql)}"
        + $"&maxResults={batch.Length}&fields=assignee,subtasks,issuetype,status&expand=changelog";

      using var response = await client.Http.GetAsync(url, ct);
      if (!response.IsSuccessStatusCode)
      {
        _logger.LogWarning(
          "JiraSprintReader: changelog -> HTTP {Status}. Lote de {Count} issues sem historico.",
          (int)response.StatusCode, batch.Length);
        continue;
      }

      var raw = await response.Content.ReadAsStringAsync(ct);
      if (JsonNode.Parse(raw) is not JsonObject body) continue;
      if (body["issues"] is not JsonArray issues) continue;

      foreach (var node in issues.OfType<JsonObject>())
      {
        var key = node["key"]?.GetValue<string>();
        if (key is null) continue;

        var changelog = node["changelog"] as JsonObject;
        issuesByKey[key] = node;
        result[key] = new JiraIssueHistory(
          ResolvePreviousAssignee(changelog),
          ResolveStatusChangedAt(changelog));
      }
    }

    var parentBySubtask = issuesByKey.Values.SelectMany(issue =>
        (issue["fields"]?["subtasks"] as JsonArray ?? []).OfType<JsonObject>()
          .Select(subtask => (Key: subtask["key"]?.GetValue<string>(), Parent: issue["key"]?.GetValue<string>())))
      .Where(link => link.Key is not null && link.Parent is not null)
      .ToDictionary(link => link.Key!, link => link.Parent!, StringComparer.OrdinalIgnoreCase);
    var resolvedFromCodingSubtask = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var codingSubtaskKeys = parentBySubtask.Keys.ToList();
    foreach (var batch in codingSubtaskKeys.Chunk(ChangelogBatchSize))
    {
      var jql = $"key in ({string.Join(",", batch)})";
      var codingIssues = await SearchDevelopmentAsync(client, jql, "parent,issuetype,assignee,status", true, ct);
      foreach (var codingIssue in codingIssues)
      {
        var type = JiraDevelopmentCompletion.Normalize(codingIssue["fields"]?["issuetype"]?["name"]?.GetValue<string>());
        if (!type.StartsWith("codificacao") || !parentBySubtask.TryGetValue(
              codingIssue["key"]!.GetValue<string>(), out var parentKey)) continue;
        var developer = JiraDevelopmentPerformer.Resolve(codingIssue) ?? JiraDevelopmentPerformer.CurrentAssignee(codingIssue);
        if (string.IsNullOrWhiteSpace(developer)) continue;
        if (result.TryGetValue(parentKey, out var parentHistory))
        {
          result[parentKey] = parentHistory with { PreviousAssignee = developer };
          resolvedFromCodingSubtask.Add(parentKey);
        }
      }
    }

    foreach (var (key, issue) in issuesByKey)
    {
      if (resolvedFromCodingSubtask.Contains(key)) continue;
      var developer = JiraDevelopmentPerformer.Resolve(issue) ?? result[key].PreviousAssignee ??
        JiraDevelopmentPerformer.CurrentAssignee(issue);
      if (developer is not null) result[key] = result[key] with { PreviousAssignee = developer };
    }

    return result;
  }

  /// <summary>
  /// Quando o status mudou pela ultima vez, lido do changelog.
  ///
  /// <para>Existe porque <c>statuscategorychangedate</c> e campo do Jira CLOUD: o Server nao
  /// devolve, e a data chegava sempre nula — a coluna de dias no status ficava vazia para
  /// toda issue. As entradas vem em ordem cronologica, entao a ultima que mexe em
  /// <c>status</c> e a que vale.</para>
  /// </summary>
  private static DateTime? ResolveStatusChangedAt(JsonObject? changelog)
  {
    if (changelog?["histories"] is not JsonArray histories) return null;

    DateTime? changed = null;
    foreach (var history in histories.OfType<JsonObject>())
    {
      if (history["items"] is not JsonArray items) continue;
      foreach (var item in items.OfType<JsonObject>())
      {
        var field = item["field"]?.GetValue<string>();
        if (!string.Equals(field, "status", StringComparison.OrdinalIgnoreCase)) continue;
        if (ParseDate(history["created"]) is { } moment) changed = moment;
      }
    }
    return changed;
  }

  /// <summary>Origem da ultima troca de responsavel no changelog. As entradas vem em ordem
  /// cronologica, entao a ultima que mexe em <c>assignee</c> e a que vale.</summary>
  private static string? ResolvePreviousAssignee(JsonObject? changelog)
  {
    if (changelog?["histories"] is not JsonArray histories) return null;

    string? previous = null;
    foreach (var history in histories.OfType<JsonObject>())
    {
      if (history["items"] is not JsonArray items) continue;
      foreach (var item in items.OfType<JsonObject>())
      {
        var field = item["field"]?.GetValue<string>();
        if (!string.Equals(field, "assignee", StringComparison.OrdinalIgnoreCase)) continue;
        var from = item["fromString"]?.GetValue<string>();
        previous = string.IsNullOrWhiteSpace(from) ? null : from;
      }
    }
    return previous;
  }


  public async Task<IReadOnlyList<JiraSprintInfo>> GetSprintOptionsAsync(
    string userId, string projectKey, CancellationToken ct = default, IReadOnlyList<long>? boardIds = null)
  {
    using var client = await _factory.CreateAsync(userId, projectKey, ct);
    if (client is null) return [];

    return await GetSprintOptionsFromClientAsync(client, projectKey, boardIds, ct);
  }

  /// <summary>Monta o JQL do time ou os candidatos a evidencia de conclusao pessoal.</summary>
  /// <param name="filterIds">Filtros dos boards do time; vazio usa o projeto.</param>
  internal static string BuildJql(JiraSprintQuery query, IReadOnlyCollection<long>? filterIds = null)
  {
    if (query.OnlyMine) return BuildDevelopmentJql(query);
    var clauses = new List<string>
    {
      "issuetype not in subTaskIssueTypes()",
      filterIds is { Count: > 0 }
        ? $"filter in ({string.Join(",", filterIds)})"
        : $"project = {query.ProjectKey}",
    };

    if (query.StartDate is not null && query.EndDate is not null)
    {
      var from = query.StartDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
      var to = query.EndDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 23:59";
      clauses.Add($"status CHANGED DURING (\"{from}\",\"{to}\")");
    }
    else if (!string.IsNullOrWhiteSpace(query.SprintName))
    {
      clauses.Add($"sprint = \"{query.SprintName.Replace("\"", "\\\"", StringComparison.Ordinal)}\"");
    }
    else
    {
      clauses.Add("sprint in openSprints()");
    }

    return string.Join(" AND ", clauses) + " ORDER BY status ASC, key ASC";
  }

  private string[] StoryPointsFields()
  {
    var configured = _configuration["Jira:StoryPointsField"];
    return !string.IsNullOrWhiteSpace(configured)
      ? [configured.Trim()]
      : JiraIssueService.StoryPointsFieldCandidates;
  }

  /// <param name="developerField">Id do campo "Desenvolvedor"; null deixa o desenvolvedor vazio.</param>
  internal JiraBoardIssue? ParseIssue(JsonObject node, string? developerField = null)
  {
    var key = node["key"]?.GetValue<string>();
    if (key is null || node["fields"] is not JsonObject fields) return null;

    var points = ResolveStoryPoints(fields, out var hasEstimate);

    return new JiraBoardIssue(
      key,
      fields["summary"]?.GetValue<string>() ?? key,
      fields["issuetype"]?["name"]?.GetValue<string>() ?? string.Empty,
      fields["status"]?["name"]?.GetValue<string>() ?? string.Empty,
      fields["status"]?["statusCategory"]?["name"]?.GetValue<string>(),
      points,
      hasEstimate,
      fields["assignee"]?["displayName"]?.GetValue<string>(),
      ParseDate(fields["statuscategorychangedate"]),
      ParseLabels(fields["labels"]),
      ParseLinks(fields["issuelinks"]),
      ParseDate(fields["created"]),
      DeveloperName: ParseDeveloper(fields, developerField));
  }

  /// <summary>Issue sem estimativa vale 0 ponto por decisao de produto, mas a ausencia
  /// e sinalizada para a tela poder avisar sobre cobertura.</summary>
  private decimal ResolveStoryPoints(JsonObject fields, out bool hasEstimate)
  {
    foreach (var name in StoryPointsFields())
    {
      var node = fields[name];
      if (node is null) continue;
      try
      {
        var value = node.GetValue<decimal>();
        hasEstimate = true;
        return value;
      }
      catch (FormatException) { }
      catch (InvalidOperationException) { }
    }

    hasEstimate = false;
    return 0m;
  }

  private static IReadOnlyList<string> ParseLabels(JsonNode? node)
    => node is not JsonArray array
      ? []
      : [.. array.Select(n => n?.GetValue<string>()).Where(s => s is not null).Select(s => s!)];

  /// <summary>Extrai os vinculos nas duas direcoes. O processo de retrabalho aponta a
  /// origem ora como outward ora como inward, e usa tipos diferentes.</summary>
  private static IReadOnlyList<JiraIssueLink> ParseLinks(JsonNode? node)
  {
    if (node is not JsonArray array) return [];

    var links = new List<JiraIssueLink>();
    foreach (var link in array.OfType<JsonObject>())
    {
      var type = link["type"]?["name"]?.GetValue<string>() ?? string.Empty;
      var outward = link["outwardIssue"]?["key"]?.GetValue<string>();
      var inward = link["inwardIssue"]?["key"]?.GetValue<string>();

      if (outward is not null) links.Add(new JiraIssueLink(type, "outward", outward));
      else if (inward is not null) links.Add(new JiraIssueLink(type, "inward", inward));
    }
    return links;
  }

  private static DateTime? ParseDate(JsonNode? node)
  {
    var raw = node?.GetValue<string>();
    return DateTime.TryParse(
      raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var value)
      ? value
      : null;
  }

  private static DateOnly? ParseDateOnly(JsonNode? node)
  {
    var raw = node?.GetValue<string>();
    return DateTime.TryParse(
      raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var value)
      ? DateOnly.FromDateTime(value)
      : null;
  }

  private async Task<JiraSprintInfo?> ResolveSprintAsync(
    JiraUserClientFactory.JiraClient client, JiraSprintQuery query, CancellationToken ct)
  {
    if (query.StartDate is not null && query.EndDate is not null) return null;

    var sprints = await GetSprintOptionsFromClientAsync(client, query.ProjectKey, query.BoardIds, ct);
    if (sprints.Count == 0) return null;

    if (!string.IsNullOrWhiteSpace(query.SprintName))
    {
      return sprints.FirstOrDefault(s =>
        string.Equals(s.Name, query.SprintName, StringComparison.OrdinalIgnoreCase));
    }

    return sprints.FirstOrDefault(s =>
      string.Equals(s.State, "active", StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>Sprints dos boards do time (ou do board do projeto), da mais recente para a mais antiga.
  /// Uma por nome: boards do mesmo time repetem nomes (ex.: "Sprint 19") e o filtro escolhe pelo nome;
  /// na repeticao fica a ativa, que e a que a sprint corrente procura.</summary>
  private async Task<IReadOnlyList<JiraSprintInfo>> GetSprintOptionsFromClientAsync(
    JiraUserClientFactory.JiraClient client, string projectKey, IReadOnlyList<long>? boardIds, CancellationToken ct)
  {
    try
    {
      var boards = boardIds is { Count: > 0 }
        ? boardIds
        : await ResolveBoardIdAsync(client, projectKey, ct) is long projectBoard ? [projectBoard] : [];

      var sprints = new List<JiraSprintInfo>();
      foreach (var boardId in boards)
      {
        var url = $"{client.Host}/rest/agile/1.0/board/{boardId}/sprint"
          + "?state=active,closed&maxResults=50";
        using var response = await client.Http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode) continue;

        var raw = await response.Content.ReadAsStringAsync(ct);
        if (JsonNode.Parse(raw) is not JsonObject body || body["values"] is not JsonArray values)
          continue;

        sprints.AddRange(values.OfType<JsonObject>().Select(ParseSprintNode).Where(s => s is not null).Select(s => s!));
      }

      return [.. sprints
        .OrderByDescending(s => string.Equals(s.State, "active", StringComparison.OrdinalIgnoreCase))
        .DistinctBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
        .OrderByDescending(s => s.StartDate ?? DateOnly.MinValue)];
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "JiraSprintReader: falha ao resolver sprint corrente.");
      return [];
    }
  }

  /// <summary>
  /// Filtro salvo de cada board (<c>/board/{id}/configuration</c>). E ele que define o que o board
  /// mostra; consultar pelo filtro separa times que dividem o mesmo projeto.
  /// </summary>
  private async Task<IReadOnlyList<long>> ResolveBoardFiltersAsync(
    JiraUserClientFactory.JiraClient client, IReadOnlyList<long>? boardIds, CancellationToken ct)
  {
    if (boardIds is not { Count: > 0 }) return [];

    var filters = new List<long>();
    foreach (var boardId in boardIds)
    {
      using var response = await client.Http.GetAsync(
        $"{client.Host}/rest/agile/1.0/board/{boardId}/configuration", ct);
      if (!response.IsSuccessStatusCode)
      {
        _logger.LogWarning(
          "JiraSprintReader: configuracao do board {Board} -> HTTP {Status}.", boardId, (int)response.StatusCode);
        continue;
      }

      var raw = await response.Content.ReadAsStringAsync(ct);
      if (JsonNode.Parse(raw)?["filter"]?["id"] is JsonNode id && long.TryParse(id.ToString(), out var filterId))
        filters.Add(filterId);
    }
    return [.. filters.Distinct()];
  }

  private async Task<long?> ResolveBoardIdAsync(
    JiraUserClientFactory.JiraClient client, string projectKey, CancellationToken ct)
  {
    var url = $"{client.Host}/rest/agile/1.0/board"
      + $"?projectKeyOrId={Uri.EscapeDataString(projectKey)}&maxResults=1";
    using var response = await client.Http.GetAsync(url, ct);
    if (!response.IsSuccessStatusCode) return null;

    var raw = await response.Content.ReadAsStringAsync(ct);
    if (JsonNode.Parse(raw) is not JsonObject body || body["values"] is not JsonArray values)
      return null;

    return values.OfType<JsonObject>().FirstOrDefault()?["id"]?.GetValue<long>();
  }

  private static JiraSprintInfo? ParseSprintNode(JsonObject node)
  {
    var name = node["name"]?.GetValue<string>();
    if (name is null) return null;

    return new JiraSprintInfo(
      node["id"]?.GetValue<long>(),
      name,
      node["state"]?.GetValue<string>(),
      ParseDateOnly(node["startDate"]),
      ParseDateOnly(node["endDate"]));
  }
}

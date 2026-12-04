using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

/// <summary>
/// GET autenticado na API do orquestrador.
/// Null em qualquer falha (offline, sem token, timeout 5s, 4xx/5xx) — exceto
/// <see cref="GetWorkflowCatalog"/>, que devolve o motivo (RIC-180).
/// </summary>
public sealed class OrchestratorApiClient(PeopleBudgetHomeState state) : IOrchestratorApi
{
  public ExecutionSnapshot? GetExecution(string executionId)
  {
    var token = state.LoadBearer();
    if (token is null) return null;

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/executions/{executionId}";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode) return null;

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      if (JsonNode.Parse(raw) is not JsonObject json) return null;

      var subProjects =
        (json["projects"] as JsonArray)
        ?? (json["subProjects"] as JsonArray)
        ?? (json["subprojects"] as JsonArray);

      return new ExecutionSnapshot(
        Status: Str(json["status"]) ?? Num(json["status"]),
        CurrentStepOrder: Str(json["currentStepOrder"]) ?? Num(json["currentStepOrder"]),
        ActivityId: Str(json["activityId"]),
        SubProjectCount: subProjects?.Count ?? 0);
    }
    catch (Exception)
    {
      return null;
    }
  }

  public AgentOutputsFailure LastAgentOutputsFailure { get; private set; } = AgentOutputsFailure.None;

  public IReadOnlyList<AgentOutputSpec>? GetAgentOutputs(string agentId, string? workflowVariant)
  {
    LastAgentOutputsFailure = AgentOutputsFailure.None;

    var token = state.LoadBearer();
    if (token is null || string.IsNullOrWhiteSpace(agentId))
    {
      LastAgentOutputsFailure = AgentOutputsFailure.NoSession;
      return null;
    }

    var canonicalName = AgentIdConvention.CanonicalName(agentId);

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/agents";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();

      if (!resp.IsSuccessStatusCode)
      {
        LastAgentOutputsFailure = resp.StatusCode switch
        {
          System.Net.HttpStatusCode.Unauthorized => AgentOutputsFailure.Unauthorized,
          System.Net.HttpStatusCode.Forbidden => AgentOutputsFailure.Forbidden,
          _ => AgentOutputsFailure.Unreachable,
        };
        return null;
      }

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      if (JsonNode.Parse(raw) is not JsonArray agents)
      {
        LastAgentOutputsFailure = AgentOutputsFailure.Unreachable;
        return null;
      }

      var agent = agents.OfType<JsonObject>().FirstOrDefault(a =>
        string.Equals(Str(a["name"]), canonicalName, StringComparison.OrdinalIgnoreCase));
      if (agent?["outputs"] is not JsonArray outputs || outputs.Count == 0)
      {
        LastAgentOutputsFailure = AgentOutputsFailure.NoOutputsDeclared;
        return null;
      }

      var specs = new List<AgentOutputSpec>();
      foreach (var item in outputs.OfType<JsonObject>())
      {
        if (!AppliesToVariant(item["workflowVariants"], workflowVariant)) continue;
        specs.Add(new AgentOutputSpec(
          Str(item["name"]) ?? string.Empty,
          Str(item["type"]) ?? string.Empty,
          item["required"] is JsonValue rv && rv.TryGetValue<bool>(out var b) && b));
      }

      if (specs.Count == 0)
        LastAgentOutputsFailure = AgentOutputsFailure.NoOutputsDeclared;

      return specs.Count > 0 ? specs : null;
    }
    catch (Exception)
    {
      LastAgentOutputsFailure = AgentOutputsFailure.Unreachable;
      return null;
    }
  }

  /// <summary>Output vale para a variante? Lista vazia/ausente = todas; variante nula nao filtra.</summary>
  private static bool AppliesToVariant(JsonNode? variantsNode, string? workflowVariant)
  {
    if (variantsNode is not JsonArray variants || variants.Count == 0) return true;
    if (string.IsNullOrWhiteSpace(workflowVariant)) return true;
    return variants.Any(v => string.Equals(Str(v), workflowVariant, StringComparison.OrdinalIgnoreCase));
  }

  public IReadOnlyList<WorkflowGateInfo>? GetWorkflowGates(string workflowName)
  {
    var token = state.LoadBearer();
    if (token is null || string.IsNullOrWhiteSpace(workflowName)) return null;

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/workflows";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode) return null;

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      if (JsonNode.Parse(raw) is not JsonArray workflows) return null;

      var wf = ResolveWorkflow(workflows, workflowName);
      if (wf?["steps"] is not JsonArray steps) return null;

      var gates = new List<WorkflowGateInfo>();
      foreach (var item in steps.OfType<JsonObject>())
      {
        var order = item["order"] is JsonValue ov && ov.TryGetValue<int>(out var o) ? o : 0;
        var approval = item["requiresApproval"] is JsonValue av && av.TryGetValue<bool>(out var b) && b;
        gates.Add(new WorkflowGateInfo(
          order,
          Str(item["agentName"]) ?? string.Empty,
          approval,
          Str(item["stepType"]) ?? Num(item["stepType"]) ?? string.Empty));
      }
      return gates.OrderBy(g => g.Order).ToList();
    }
    catch (Exception)
    {
      return null;
    }
  }

  /// <summary>
  /// Resolve o workflow por identificador ESTAVEL antes de cair no nome de exibicao
  /// (RIC-254): <c>id</c>, depois <c>catalogKey</c>, so entao <c>name</c>.
  ///
  /// <para>Casar so por <c>name</c> quebrava calado: o identificador que skills e hooks citam
  /// e <c>sdd-simple</c>, mas o Portal renomeou o workflow para "SDD - Fullstack" e o
  /// <c>workflow_gates</c> passou a cair em fail-safe com todos os gates ligados. Nome de
  /// exibicao e editavel por gente; identificador nao deveria ser.</para>
  /// </summary>
  /// <param name="workflows">Lista crua de workflows devolvida pela API.</param>
  /// <param name="workflowRef">Referencia informada pelo chamador: id, catalogKey ou nome.</param>
  private static JsonObject? ResolveWorkflow(JsonArray workflows, string workflowRef)
  {
    var candidates = workflows.OfType<JsonObject>().ToList();

    return Match(candidates, "id", workflowRef)
      ?? Match(candidates, "catalogKey", workflowRef)
      ?? Match(candidates, "name", workflowRef);
  }

  private static JsonObject? Match(List<JsonObject> workflows, string field, string value)
    => workflows.FirstOrDefault(w =>
      string.Equals(Str(w[field]), value, StringComparison.OrdinalIgnoreCase));

  /// <summary>Diferente dos demais GETs desta classe, devolve o MOTIVO da falha
  /// (RIC-180): o gate de workflow e a unica superficie que o usuario ve, e
  /// "catalogo vazio" mascarava token vencido e API fora do ar.</summary>
  public WorkflowCatalogResult GetWorkflowCatalog()
  {
    var token = state.LoadBearer();
    if (token is null) return WorkflowCatalogResult.Failed(EWorkflowCatalogFailure.MissingToken);

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/workflows";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode)
        return WorkflowCatalogResult.Failed(
          resp.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
            ? EWorkflowCatalogFailure.Unauthorized
            : EWorkflowCatalogFailure.ApiError);

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      return ParseCatalogPayload(raw);
    }
    catch (Exception)
    {
      return WorkflowCatalogResult.Failed(EWorkflowCatalogFailure.ApiUnreachable);
    }
  }

  public WorkspaceInfo? GetMyWorkspace()
  {
    var token = state.LoadBearer();
    if (token is null) return null;

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/users/me/workspace";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode) return null;

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      if (JsonNode.Parse(raw) is not JsonObject json) return null;

      var projectId = Str(json["projectId"]);
      var subProjectId = Str(json["subProjectId"]);
      if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(subProjectId)) return null;

      return new WorkspaceInfo(
        projectId,
        Str(json["projectName"]) ?? string.Empty,
        subProjectId,
        Str(json["subProjectName"]) ?? string.Empty,
        Str(json["path"]));
    }
    catch (Exception)
    {
      return null;
    }
  }

  /// <summary>Contexto de bootstrap da sessao (RIC-236). Segue a disciplina da RIC-180:
  /// devolve o MOTIVO da falha, nunca um contexto vazio que o agente leria como
  /// "esta pessoa nao tem projeto nenhum".</summary>
  public SessionContextResult GetSessionContext()
  {
    var token = state.LoadBearer();
    if (token is null) return SessionContextResult.Failed(ESessionContextFailure.MissingToken);

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/users/me/session-context";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode)
        return SessionContextResult.Failed(
          resp.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
            ? ESessionContextFailure.Unauthorized
            : ESessionContextFailure.ApiError);

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      return ParseSessionContextPayload(raw);
    }
    catch (Exception)
    {
      return SessionContextResult.Failed(ESessionContextFailure.ApiUnreachable);
    }
  }

  /// <summary>Traduz o corpo de <c>GET /api/users/me/session-context</c>. Funcao PURA
  /// (sem IO) para ser testavel sem API no ar. Corpo que nao e objeto JSON, ou sem bloco
  /// <c>user</c>, vira <see cref="ESessionContextFailure.InvalidPayload"/> — colecao vazia
  /// e resposta legitima, objeto malformado nao.</summary>
  public static SessionContextResult ParseSessionContextPayload(string? raw)
  {
    JsonNode? parsed;
    try
    {
      parsed = string.IsNullOrWhiteSpace(raw) ? null : JsonNode.Parse(raw);
    }
    catch (Exception)
    {
      return SessionContextResult.Failed(ESessionContextFailure.InvalidPayload);
    }

    if (parsed is not JsonObject json || json["user"] is not JsonObject user)
      return SessionContextResult.Failed(ESessionContextFailure.InvalidPayload);

    var projects = (json["projects"] as JsonArray ?? [])
      .OfType<JsonObject>()
      .Select(p => new SessionProject(
        Str(p["id"]) ?? string.Empty,
        Str(p["name"]) ?? string.Empty,
        Str(p["slug"]) ?? string.Empty,
        Str(p["role"]) ?? string.Empty,
        Bool(p["isActive"])))
      .Where(p => p.Name.Length > 0)
      .ToArray();

    var subProjects = (json["subProjects"] as JsonArray ?? [])
      .OfType<JsonObject>()
      .Select(s => new SessionSubProject(
        Str(s["id"]) ?? string.Empty,
        Str(s["name"]) ?? string.Empty,
        Str(s["stackKey"]),
        Bool(s["isDefault"]),
        Str(s["path"]),
        Bool(s["isKnowledgeBaseHub"])))
      .Where(s => s.Name.Length > 0)
      .ToArray();

    var workflows = (json["workflows"] as JsonArray ?? [])
      .OfType<JsonObject>()
      .Select(w => new SessionWorkflow(
        Str(w["name"]) ?? string.Empty,
        Str(w["title"]) ?? string.Empty,
        Str(w["useWhen"]),
        Bool(w["isShared"])))
      .Where(w => w.Name.Length > 0 && w.Title.Length > 0)
      .ToArray();

    var squads = (json["squads"] as JsonArray ?? [])
      .OfType<JsonObject>()
      .Select(s => Str(s["name"]) ?? string.Empty)
      .Where(name => name.Length > 0)
      .ToArray();

    var active = json["activeProject"] as JsonObject;

    var bootstrap = (json["bootstrapDocuments"] as JsonArray ?? [])
      .OfType<JsonObject>()
      .Select(b => new SessionBootstrapFile(
        Str(b["fileName"]) ?? string.Empty,
        Str(b["version"]) ?? string.Empty,
        Str(b["contentHash"])))
      .Where(b => b.FileName.Length > 0)
      .ToArray();

    return SessionContextResult.Ok(new SessionContext(
      Str(user["id"]) ?? string.Empty,
      Str(user["email"]) ?? string.Empty,
      Str(user["displayName"]) ?? string.Empty,
      squads,
      projects,
      active is null ? null : new SessionProject(
        Str(active["id"]) ?? string.Empty,
        Str(active["name"]) ?? string.Empty,
        Str(active["slug"]) ?? string.Empty,
        Str(active["role"]) ?? string.Empty,
        true),
      subProjects,
      workflows,
      bootstrap));
  }

  /// <summary>Traduz o corpo de <c>GET /api/workflows</c> em catalogo. Funcao PURA
  /// (sem IO) para ser testavel — o cliente HTTP em si depende de API no ar.
  /// Descarta workflow sem nome, inativo ou sem titulo de catalogo; payload que nao
  /// e array JSON vira <see cref="EWorkflowCatalogFailure.InvalidPayload"/>.</summary>
  public static WorkflowCatalogResult ParseCatalogPayload(string? raw)
  {
    JsonNode? parsed;
    try
    {
      parsed = string.IsNullOrWhiteSpace(raw) ? null : JsonNode.Parse(raw);
    }
    catch (Exception)
    {
      return WorkflowCatalogResult.Failed(EWorkflowCatalogFailure.InvalidPayload);
    }

    if (parsed is not JsonArray workflows)
      return WorkflowCatalogResult.Failed(EWorkflowCatalogFailure.InvalidPayload);

    var entries = new List<WorkflowCatalogEntry>();
    foreach (var wf in workflows.OfType<JsonObject>())
    {
      var name = Str(wf["name"]);
      if (string.IsNullOrWhiteSpace(name)) continue;

      var isActive = wf["isActive"] is not JsonValue av || !av.TryGetValue<bool>(out var a) || a;
      if (!isActive) continue;

      var title = Str(wf["catalogTitle"]);
      if (string.IsNullOrWhiteSpace(title)) continue;

      entries.Add(new WorkflowCatalogEntry(Str(wf["catalogKey"]) ?? name, title));
    }
    return WorkflowCatalogResult.Ok(entries);
  }

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

  private static bool Bool(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<bool>(out var b) && b;

  private static string? Num(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<double>(out var d)
      ? (d == Math.Floor(d) ? ((long)d).ToString() : d.ToString(System.Globalization.CultureInfo.InvariantCulture))
      : null;
}

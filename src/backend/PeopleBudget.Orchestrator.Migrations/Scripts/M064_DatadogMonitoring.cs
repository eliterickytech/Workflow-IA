using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Monitoramento do RH - Orcamento pelo MCP remoto oficial do Datadog (producao, site US1).
///
/// <list type="bullet">
/// <item>Servidor <c>datadog</c> no escopo do projeto HR PeopleBudget, como o <c>figma</c>: transporte
/// HTTP, credencial <c>UserToken</c> (cada usuario cadastra o PROPRIO PAT em Configuracao pessoal >
/// MCPs com token proprio) enviada como <c>Authorization: Bearer</c>. Nenhum token nasce aqui.</item>
/// <item>Toolsets core, alerting, dashboards, error-tracking e apm, com as escritas destrutivas
/// cortadas na URL (<c>omit_tools</c>): sobra leitura, criar monitor (rascunho) e criar/editar
/// notebook.</item>
/// <item>Tools no catalogo, skill <c>datadog-monitoring</c> e agente <c>DatadogMonitor</c>, que parte do
/// dashboard RH - Orcamento (<c>q7h-iad-mhu</c>).</item>
/// </list>
///
/// Idempotente: servidor existente tem URL, auth e tools alinhados; tool e atribuicao nao duplicam.
/// </summary>
public sealed class M064_DatadogMonitoring : IMigration
{
  public string Version => "1.63.0";
  public string Name => "MCP datadog (producao US1) com PAT pessoal, skill datadog-monitoring e agente DatadogMonitor";

  private const string ProjectSlug = "hr-peoplebudget";
  private const string ServerName = "datadog";
  private const string SkillName = "datadog-monitoring";
  private const string AgentName = "DatadogMonitor";

  private const string Endpoint = "https://mcp.datadoghq.com/api/unstable/mcp-server/mcp";
  private static readonly string[] Toolsets = ["core", "alerting", "dashboards", "error-tracking", "apm"];

  /// <summary>Escritas dos toolsets que o agente nao pode fazer: apagar/alterar dashboard, notebook,
  /// error tracking e regras de APM.</summary>
  private static readonly string[] Omitted =
  [
    "delete_datadog_notebook", "recover_datadog_notebook", "upsert_datadog_dashboard", "delete_datadog_dashboard",
    "update_datadog_error_tracking_issue", "manage_datadog_error_tracking_issue_comments",
    "manage_datadog_error_tracking_issue_links", "create_apm_sampling_rule", "update_apm_sampling_rule",
    "delete_apm_sampling_rule", "create_apm_service_remapping_rule", "update_apm_service_remapping_rule",
    "reorder_apm_service_remapping_rules", "delete_apm_service_remapping_rule",
  ];

  public static string ServerUrl => $"{Endpoint}?toolsets={string.Join(',', Toolsets)}&omit_tools={string.Join(',', Omitted)}";

  public static readonly (string Name, string Description)[] Tools =
  [
    ("get_datadog_dashboard", "Widgets, queries e variaveis de um dashboard (RH - Orcamento: q7h-iad-mhu)"),
    ("search_datadog_dashboards", "Lista dashboards"),
    ("search_datadog_monitors", "Monitores com status e condicao de alerta"),
    ("search_datadog_monitor_groups", "Grupos de monitor e seus estados"),
    ("validate_datadog_monitor", "Valida a definicao de um monitor antes de criar"),
    ("get_datadog_monitor_templates", "Modelos de monitor e exemplos de query"),
    ("get_monitor_coverage", "Sinais de service/host sem monitor"),
    ("create_datadog_monitor", "Cria monitor em RASCUNHO (nao notifica); so com confirmacao do usuario"),
    ("search_datadog_slos", "SLOs por nome, tag ou tipo"),
    ("search_datadog_incidents", "Incidentes com estado e severidade"),
    ("get_datadog_incident", "Detalhe de um incidente"),
    ("search_datadog_events", "Eventos: alertas, deploys, mudancas de estado"),
    ("search_datadog_logs", "Busca de logs com filtros"),
    ("analyze_datadog_logs", "Analise de logs por SQL (contagens, agrupamentos)"),
    ("get_datadog_metric", "Serie de uma metrica (historica ou em tempo real)"),
    ("get_datadog_metric_context", "Metadados, tags e valores de tag de uma metrica"),
    ("search_datadog_metrics", "Lista metricas disponiveis"),
    ("search_datadog_hosts", "Hosts monitorados"),
    ("search_datadog_entities", "Catalogo de servicos: dono e dependencias"),
    ("search_datadog_spans", "Spans de APM com filtros"),
    ("aggregate_spans", "Agregacoes sobre spans (contagem, percentis)"),
    ("get_datadog_trace", "Trace completo por id"),
    ("search_datadog_rum_events", "Eventos de RUM (front-end)"),
    ("aggregate_rum_events", "Agregacoes de RUM"),
    ("search_datadog_error_tracking_issues", "Issues do Error Tracking (logs, RUM, traces)"),
    ("get_datadog_error_tracking_issue", "Detalhe de uma issue do Error Tracking"),
    ("analyze_datadog_error_tracking_errors", "Agrega amostras de erro"),
    ("get_datadog_error_tracking_analytics", "Contagem diaria de issues por estado e categoria"),
    ("apm_get_service_health", "Saude atual do service e sinais que a explicam"),
    ("apm_latency_bottleneck_summary", "Resumo de gargalos de latencia na janela"),
    ("apm_query_trace", "SQL somente leitura sobre os spans de um trace"),
    ("apm_discover_span_tags", "Tags disponiveis nos spans"),
    ("search_datadog_notebooks", "Busca notebooks"),
    ("get_datadog_notebook", "Le um notebook"),
    ("create_datadog_notebook", "Cria notebook de investigacao; so com confirmacao do usuario"),
    ("edit_datadog_notebook", "Edita notebook de investigacao; so com confirmacao do usuario"),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;
    var project = await db.GetCollection<BsonDocument>("projects").Find(new BsonDocument("slug", ProjectSlug)).FirstOrDefaultAsync();
    if (project is null)
    {
      Console.WriteLine($"  [SKIP] projeto '{ProjectSlug}' nao existe neste banco.");
      return;
    }
    var projectId = project["_id"];

    await UpsertServerAsync(db, projectId, now);
    var toolIds = await UpsertToolsAsync(db, now);
    var skillId = await UpsertSkillAsync(db, projectId, now);
    await UpsertAgentAsync(db, projectId, skillId, toolIds, now);
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new InvalidOperationException("Rollback apagaria tokens pessoais ja cadastrados para o datadog; exige plano explicito.");

  private static async Task UpsertServerAsync(IMongoDatabase db, BsonValue projectId, DateTime now)
  {
    var servers = db.GetCollection<BsonDocument>("mcp_servers");
    var filter = new BsonDocument { { "name", ServerName }, { "projectId", projectId } };
    var existing = await servers.Find(filter).FirstOrDefaultAsync();
    var serverId = existing?["_id"] ?? M062_DbScripts.Id();

    var entries = existing?.GetValue("tools", new BsonArray()).AsBsonArray ?? new BsonArray();
    foreach (var (name, description) in Tools)
      if (!entries.OfType<BsonDocument>().Any(t => t.GetValue("name", string.Empty) == name))
        entries.Add(new BsonDocument
        {
          { "_id", M062_DbScripts.Id() }, { "mcpServerId", serverId }, { "name", name },
          { "description", description }, { "isEnabled", true }, { "requires", new BsonArray() },
        });

    var auth = new BsonDocument
    {
      { "mode", "UserToken" }, { "envVar", BsonNull.Value }, { "header", BsonNull.Value }, { "scheme", BsonNull.Value },
      { "encoding", "Raw" }, { "fallbackIntegration", BsonNull.Value },
      { "helpUrl", "https://app.datadoghq.com/personal-settings/personal-access-tokens" },
    };

    if (existing is null)
    {
      await servers.InsertOneAsync(new BsonDocument
      {
        { "_id", serverId }, { "name", ServerName }, { "transport", "StreamableHttp" }, { "serverUrl", ServerUrl },
        { "command", BsonNull.Value }, { "args", new BsonArray() }, { "environment", new BsonDocument() },
        { "isActive", true }, { "tools", entries }, { "category", "Personal" }, { "requires", new BsonArray() },
        { "projectId", projectId }, { "createdAt", now }, { "createdBy", M062_DbScripts.Id(M062_DbScripts.SystemUser) },
        { "updatedAt", now }, { "updatedBy", BsonNull.Value }, { "provenance", BsonNull.Value }, { "auth", auth },
      });
      Console.WriteLine($"  [OK] servidor MCP '{ServerName}' criado no projeto {ProjectSlug} ({Tools.Length} tools).");
      return;
    }

    await servers.UpdateOneAsync(new BsonDocument("_id", serverId), Builders<BsonDocument>.Update
      .Set("transport", "StreamableHttp").Set("serverUrl", ServerUrl).Set("auth", auth)
      .Set("tools", entries).Set("updatedAt", now));
    Console.WriteLine($"  [OK] servidor MCP '{ServerName}' ja existia; URL, auth e tools alinhados.");
  }

  private static async Task<List<BsonValue>> UpsertToolsAsync(IMongoDatabase db, DateTime now)
  {
    var tools = db.GetCollection<BsonDocument>("tools");
    foreach (var (name, description) in Tools)
      await tools.UpdateOneAsync(new BsonDocument("name", name), Builders<BsonDocument>.Update
        .SetOnInsert("_id", M062_DbScripts.Id()).SetOnInsert("name", name).SetOnInsert("displayName", name)
        .SetOnInsert("content", $"Datadog (producao US1): {description}.")
        .SetOnInsert("whenToUse", string.Empty).SetOnInsert("example", string.Empty)
        .SetOnInsert("createdBy", M062_DbScripts.Id(M062_DbScripts.SystemUser)).SetOnInsert("projectId", BsonNull.Value)
        .SetOnInsert("createdAt", now).SetOnInsert("isActive", true),
        new UpdateOptions { IsUpsert = true });

    var docs = await tools.Find(Builders<BsonDocument>.Filter.In("name", Tools.Select(t => t.Name))).ToListAsync();
    return docs.Select(d => d["_id"]).ToList();
  }

  private static async Task<BsonValue> UpsertSkillAsync(IMongoDatabase db, BsonValue projectId, DateTime now)
  {
    var skills = db.GetCollection<BsonDocument>("skills");
    var content = SeedResources.ReadResourceText($"skill-content:{SkillName}.SKILL.txt");
    var existing = await skills.Find(new BsonDocument("name", SkillName)).FirstOrDefaultAsync();
    var skillId = existing?.GetValue("_id") ?? M062_DbScripts.Id();
    await skills.UpdateOneAsync(new BsonDocument("name", SkillName), Builders<BsonDocument>.Update
      .Set("content", content)
      .Set("description", "Monitorar o RH - Orcamento em producao pelo MCP datadog: saude, erros, lentidao, alertas, incidentes e investigacao.")
      .Set("displayName", "Monitoramento Datadog (MCP)").Set("isActive", true).Set("updatedAt", now)
      .SetOnInsert("_id", skillId).SetOnInsert("name", SkillName).SetOnInsert("category", "DevOps")
      .SetOnInsert("mCPServerName", ServerName).SetOnInsert("mCPToolName", BsonNull.Value)
      .SetOnInsert("autoInvoke", false).SetOnInsert("isReadOnly", false)
      .SetOnInsert("requires", new BsonArray { $"project:{ProjectSlug}" }).SetOnInsert("projectId", projectId)
      .SetOnInsert("parameters", new BsonArray()).SetOnInsert("attachments", new BsonArray())
      .SetOnInsert("provenance", BsonNull.Value).SetOnInsert("createdAt", now)
      .SetOnInsert("createdBy", M062_DbScripts.Id(M062_DbScripts.SystemUser)),
      new UpdateOptions { IsUpsert = true });
    Console.WriteLine($"  [OK] skill '{SkillName}' cadastrada no projeto {ProjectSlug}.");
    return skillId;
  }

  private static async Task UpsertAgentAsync(IMongoDatabase db, BsonValue projectId, BsonValue skillId, List<BsonValue> toolIds, DateTime now)
  {
    var agents = db.GetCollection<BsonDocument>("agents");
    var source = await agents.Find(new BsonDocument("name", "ExecuteScriptsDB")).FirstOrDefaultAsync()
      ?? await agents.Find(new BsonDocument("name", "MongoDbSpecialist")).FirstOrDefaultAsync();
    if (source is null)
    {
      Console.WriteLine($"  [SKIP] sem agente modelo: '{AgentName}' nao criado.");
      return;
    }

    var existing = await agents.Find(new BsonDocument("name", AgentName)).FirstOrDefaultAsync();
    var agent = existing ?? source.DeepClone().AsBsonDocument;
    agent["_id"] = existing?.GetValue("_id") ?? M062_DbScripts.Id();
    agent["name"] = AgentName;
    agent["displayName"] = "Monitor Datadog";
    agent["description"] = "Monitora o RH - Orcamento em producao pelo Datadog: saude do dashboard, monitores, incidentes, erros, logs, APM e metricas; investiga e propoe monitor ou notebook.";
    agent["projectId"] = projectId;
    agent["isActive"] = true;
    agent["promptFormId"] = BsonNull.Value;
    agent["promptFormIdWhenRefined"] = BsonNull.Value;
    agent["subProjectScope"] = BsonNull.Value;
    if (existing is null) agent["createdAt"] = now;
    agent["sectionData"] = new BsonDocument();
    agent["fields"] = new BsonArray();
    agent["outputs"] = new BsonArray();
    agent["subAgentIds"] = new BsonArray();
    agent["skills"] = new BsonArray { Assignment("skillId", skillId, projectId, now) };
    agent["tools"] = new BsonArray(toolIds.Select(id => Assignment("toolId", id, projectId, now)));
    agent["instructions"] = new BsonArray
    {
      new BsonDocument
      {
        { "_id", M062_DbScripts.Id() }, { "category", "persona" }, { "order", 1 }, { "projectId", projectId },
        { "content", "Voce e DatadogMonitor, responsavel por acompanhar o RH - Orcamento (HR PeopleBudget) em producao. "
          + "Siga a skill datadog-monitoring: comece sempre pelo dashboard RH - Orcamento (q7h-iad-mhu) para descobrir services, "
          + "tags e metricas do projeto, responda com numeros, queries e links do Datadog, e destaque primeiro o que for critico. "
          + "Producao e somente leitura: criar monitor (sempre rascunho) ou notebook so com pedido e confirmacao explicita do usuario. "
          + "Se a tool disser que falta o token, oriente cadastrar o PAT em Configuracao pessoal > MCPs com token proprio > datadog." },
      },
    };
    agent["updatedAt"] = now;
    await agents.ReplaceOneAsync(new BsonDocument("name", AgentName), agent, new ReplaceOptions { IsUpsert = true });
    Console.WriteLine($"  [OK] agente '{AgentName}' cadastrado no projeto {ProjectSlug} com {toolIds.Count} tool(s).");
  }

  private static BsonDocument Assignment(string key, BsonValue id, BsonValue projectId, DateTime now) => new()
  {
    { "_id", M062_DbScripts.Id() }, { key, id }, { "isActive", true }, { "projectId", projectId }, { "createdAt", now }, { "updatedAt", BsonNull.Value },
  };
}

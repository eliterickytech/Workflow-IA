using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Scripts de banco cadastrados no Portal, servidos pelos servidores por ambiente
/// (<c>mongodb-dev</c>, <c>mongodb-prod</c>). O AMBIENTE e o do servidor chamado: o agente
/// escolhe DEV ou PROD escolhendo o servidor, e nao ha argumento que troque isso.
///
/// <para>A execucao roda em background e a tool devolve o <c>runId</c> na hora. O agente
/// acompanha com <see cref="DbScriptTools.Wait"/>, que so volta quando o progresso chega ao
/// proximo multiplo de 5% ou a execucao termina: um retorno por aviso de progresso.</para>
/// </summary>
public sealed class DbScriptMcpToolSet(
  IDbScriptService scripts,
  ICurrentUserService currentUser,
  NativeMcpInvocationContext? context = null) : INativeMcpToolSet
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new NativeMcpTool(DbScriptTools.List,
      "Lista os scripts de banco cadastrados no Portal para o projeto: chave, nome, descricao, competencias (read, extraction, write), ambientes permitidos e parametros com tipo. Use para o usuario escolher o script.",
      """{"type":"object","properties":{"search":{"type":"string","description":"Trecho da chave, nome, categoria ou descricao"},"includeInactive":{"type":"boolean","description":"Inclui os ainda nao convertidos (inativos)"}}}"""),
    new NativeMcpTool(DbScriptTools.Get,
      "Detalha um script pela chave: parametros, passos (pipeline, filtro, update) e versao.",
      """{"type":"object","properties":{"script":{"type":"string","description":"Chave do script (db_script_list)"}},"required":["script"]}"""),
    new NativeMcpTool(DbScriptTools.Run,
      "Executa um script em background no ambiente DESTE servidor e devolve o runId na hora. Leitura: mode=extract gera CSV. Datadog RUM usa o MCP datadog com token pessoal do banco, somente PROD, sem tenant MongoDB. Escrita: primeiro mode=dryRun (gera backup e conta o que seria afetado), mostre ao usuario, e so com a confirmacao dele mode=apply com o dryRunId. Sem ISSUE, outputPath (pasta absoluta) e obrigatorio. GUIDs sao convertidos para CSUUID.",
      """{"type":"object","properties":{"script":{"type":"string","description":"Chave do script"},"tenant":{"type":"string","description":"Cliente ou database do tenant (product_db_list_tenants)"},"mode":{"type":"string","enum":["extract","dryRun","apply"],"description":"Padrao: extract para leitura, dryRun para escrita"},"parameters":{"type":"object","description":"Valores por nome do parametro, ex.: {\"BudgetCycleId\":\"C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898\"}. Lista aceita array."},"dryRunId":{"type":"string","description":"Obrigatorio no apply: runId do dry-run concluido"},"issue":{"type":"string","description":"ISSUE associada; o arquivo vai para data/{slug}/out/{ISSUE}/extracoes"},"outputPath":{"type":"string","description":"Pasta absoluta de destino; obrigatoria sem ISSUE"}},"required":["script"]}"""),
    new NativeMcpTool(DbScriptTools.Wait,
      "Aguarda a execucao avancar ate o proximo multiplo de stepPercent (padrao 5) ou terminar, e devolve o andamento. Chame de novo ate status final, informando o progresso ao usuario a cada retorno.",
      """{"type":"object","properties":{"runId":{"type":"string"},"stepPercent":{"type":"integer","description":"Padrao 5"},"timeoutSeconds":{"type":"integer","description":"Padrao 50, maximo 110"}},"required":["runId"]}"""),
    new NativeMcpTool(DbScriptTools.Cancel,
      "Cancela uma execucao em fila ou em andamento (entre lotes).",
      """{"type":"object","properties":{"runId":{"type":"string"}},"required":["runId"]}"""),
  ];

  public IReadOnlyList<NativeMcpTool> Tools => Catalog;

  public bool Handles(string toolName)
    => Catalog.Any(tool => string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase));

  public async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    var server = context?.Server;
    var environment = server?.Variable(ProductDatabaseTools.EnvironmentVariable)
      ?? throw new ArgumentException($"{toolName} so existe nos servidores de banco por ambiente (mongodb-dev, mongodb-prod).");
    if (server!.ProjectId is not Guid projectId)
      throw new InvalidOperationException($"O servidor '{server.Name}' nao pertence a um projeto.");

    var actor = DbScriptAccessPolicy.ActorOf(currentUser);
    if (!actor.CanUseScripts)
      throw new ArgumentException("Scripts de banco: acesso so para Desenvolvedor e Administrador.");

    switch (toolName.ToLowerInvariant())
    {
      case DbScriptTools.List:
      {
        var search = NativeMcpArguments.Optional(arguments, "search");
        var list = (await scripts.ListAsync(projectId, NativeMcpArguments.OptionalBool(arguments, "includeInactive", false), ct))
          .Where(s => search is null || new[] { s.Key, s.Name, s.Category, s.Description }
            .Any(f => f.Contains(search, StringComparison.OrdinalIgnoreCase)))
          .ToList();
        return Serialize(new
        {
          environment,
          count = list.Count,
          scripts = list.Select(s => new
          {
            key = s.Key, name = s.Name, category = s.Category, description = s.Description, active = s.IsActive,
            version = s.Version, capabilities = s.Capabilities, environments = s.Environments,
            runnableHere = s.IsActive && s.AllowsEnvironment(environment), writes = s.Writes, isDatadog = s.IsDatadog,
            parameters = s.Parameters.Select(p => new { name = p.Name, type = p.Type, required = p.Required, label = p.Label }),
          }),
        });
      }

      case DbScriptTools.Get:
      {
        var s = await scripts.GetAsync(projectId, NativeMcpArguments.Required(arguments, "script"), ct);
        return Serialize(new
        {
          key = s.Key, name = s.Name, category = s.Category, description = s.Description, active = s.IsActive,
          version = s.Version, capabilities = s.Capabilities, environments = s.Environments, writes = s.Writes, isDatadog = s.IsDatadog,
          parameters = s.Parameters, steps = s.Steps,
        });
      }

      case DbScriptTools.Run:
      {
        var key = NativeMcpArguments.Required(arguments, "script");
        var script = await scripts.GetAsync(projectId, key, ct);
        var mode = NativeMcpArguments.Optional(arguments, "mode")
          ?? (script.Writes ? DbScriptRunModes.DryRun : DbScriptRunModes.Extract);
        var dryRunId = NativeMcpArguments.Optional(arguments, "dryRunId");
        var run = await scripts.StartRunAsync(new DbScriptRunRequest(
          projectId, key, environment, script.IsDatadog ? "" : NativeMcpArguments.Required(arguments, "tenant"), Parameters(arguments), mode,
          dryRunId is null ? null : Guid.Parse(dryRunId), NativeMcpArguments.Optional(arguments, "issue"),
          NativeMcpArguments.Optional(arguments, "outputPath"), "harness"), actor, ct);
        return Serialize(Describe(run, "Execucao em fila. Acompanhe com db_script_run_wait e informe o progresso a cada retorno."));
      }

      case DbScriptTools.Wait:
      {
        var timeout = TimeSpan.FromSeconds(Math.Clamp(NativeMcpArguments.OptionalInt(arguments, "timeoutSeconds", 50), 5, 110));
        var run = await scripts.WaitRunAsync(projectId, RunId(arguments), NativeMcpArguments.OptionalInt(arguments, "stepPercent", 5), timeout, ct);
        return Serialize(Describe(run, null));
      }

      case DbScriptTools.Cancel:
        return Serialize(Describe(await scripts.CancelRunAsync(projectId, RunId(arguments), actor, ct), null));

      default:
        throw new ArgumentException($"Tool '{toolName}' nao pertence ao conjunto de scripts de banco.");
    }
  }

  /// <summary>O objeto <c>parameters</c> chega como JSON (objeto ou texto com o objeto).</summary>
  private static IReadOnlyDictionary<string, JsonElement> Parameters(IReadOnlyDictionary<string, object> arguments)
  {
    if (!arguments.TryGetValue("parameters", out var raw) || raw is null) return new Dictionary<string, JsonElement>();
    var json = raw is JsonElement element ? (element.ValueKind == JsonValueKind.String ? element.GetString() : element.GetRawText()) : raw.ToString();
    if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, JsonElement>();
    try
    {
      return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? new Dictionary<string, JsonElement>();
    }
    catch (JsonException)
    {
      throw new ArgumentException("'parameters' deve ser um objeto JSON com os valores por nome do parametro.");
    }
  }

  private static Guid RunId(IReadOnlyDictionary<string, object> arguments)
    => Guid.TryParse(NativeMcpArguments.Required(arguments, "runId"), out var id) ? id : throw new ArgumentException("runId invalido.");

  internal static object Describe(DbScriptRun run, string? hint) => new
  {
    runId = run.Id,
    script = run.ScriptKey,
    version = run.ScriptVersion,
    environment = run.Environment,
    tenant = run.Tenant,
    mode = run.Mode,
    status = run.Status,
    percent = run.Progress.Percent,
    processed = run.Progress.Processed,
    total = run.Progress.Total,
    step = run.Progress.StepId,
    readWindow = run.ReadWindow,
    files = run.Files.Select(f => new { step = f.StepId, path = f.Path, rows = f.Rows, role = f.Role }),
    writes = run.WriteResults.Select(w => new
    {
      step = w.StepId, kind = w.Kind, matched = w.Matched, modified = w.Modified, deleted = w.Deleted, simulated = w.Simulated,
    }),
    dryRunId = run.DryRunId,
    error = run.Error,
    hint = hint ?? NextHint(run),
  };

  private static string? NextHint(DbScriptRun run) => run.Status switch
  {
    DbScriptRunStatuses.Succeeded when run.Mode == DbScriptRunModes.DryRun
      => "Dry-run concluido. Mostre ao usuario o que seria afetado e o backup; so com a confirmacao dele chame db_script_run com mode=apply e dryRunId=runId.",
    DbScriptRunStatuses.Succeeded => "Concluido. Informe o(s) arquivo(s) gerado(s).",
    DbScriptRunStatuses.Failed or DbScriptRunStatuses.Cancelled => "Execucao encerrada sem sucesso; informe o erro ao usuario.",
    _ => "Em andamento: chame db_script_run_wait de novo.",
  };

  private static string Serialize(object payload) => JsonSerializer.Serialize(payload, JsonOptions);
}

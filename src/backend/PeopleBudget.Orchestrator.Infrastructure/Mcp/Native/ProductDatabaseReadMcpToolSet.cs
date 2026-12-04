using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Leitura da base do PRODUTO como tools proprias (RIC-229) — e o que permite o modo
/// `Base de dados` da tela Pergunte para IA responder "quantas empresas ativas".
///
/// Toda saida carrega o campo <c>query</c> com a consulta executada, inclusive a
/// versao em `mongosh`. E o que alimenta o "Veja a consulta" na resposta: sem isso o
/// usuario recebe um numero sem como conferir, e a diferenca entre 21 (todas) e 19
/// (so as ativas) fica invisivel.
///
/// <para>As mesmas tools servem os servidores por ambiente (<c>mongodb-dev</c>,
/// <c>mongodb-prod</c>). Chamada por um deles, a leitura usa a credencial que o admin do projeto
/// cadastrou para aquele ambiente e so aceita tenant mapeado em <c>TenantInformation</c>,
/// informado pelo nome do cliente ou pelo database. Chamada pelo servidor proprio, segue no
/// tenant de desenvolvimento de sempre.</para>
/// </summary>
public sealed class ProductDatabaseReadMcpToolSet : INativeMcpToolSet
{
  private const string ListTenants = ProductDatabaseTools.ListTenants;
  private const string ListCollections = ProductDatabaseTools.ListCollections;
  private const string Find = ProductDatabaseTools.Find;
  private const string Count = ProductDatabaseTools.Count;
  private const string Aggregate = ProductDatabaseTools.Aggregate;
  private const string Explain = ProductDatabaseTools.Explain;
  private const string Indexes = ProductDatabaseTools.Indexes;
  private const string Stats = ProductDatabaseTools.Stats;

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new NativeMcpTool(ProductDatabaseTools.ExplainQuery,
      "Plano completo do find/pipeline real. Aceita projecao, skip, limit, collation e hint. queryPlanner por padrao; executionStats executa a leitura com teto de 15s. Nao usar MQL aproximada como plano da aplicacao.",
      """{"type":"object","properties":{"tenant":{"type":"string"},"database":{"type":"string"},"collection":{"type":"string"},"filterJson":{"type":"string"},"sortJson":{"type":"string"},"projectionJson":{"type":"string"},"pipelineJson":{"type":"string"},"collationJson":{"type":"string"},"hintJson":{"type":"string"},"limit":{"type":"integer"},"skip":{"type":"integer"},"executionStats":{"type":"boolean"}},"required":["collection"]}"""),
    new NativeMcpTool(
      ListTenants,
      "Lista os tenants (clientes) do ambiente deste servidor: nome do cliente, nome curto, database e se esta ativo. Use para achar o tenant antes de consultar; as outras tools aceitam o nome do cliente ou o database.",
      """
      {"type":"object","properties":{"search":{"type":"string","description":"Trecho do nome do cliente ou do database para filtrar"},"includeInactive":{"type":"boolean","description":"Inclui tenants inativos (padrao false)"}}}
      """),
    new NativeMcpTool(
      ListCollections,
      "Lista as colecoes da base do produto (tenant ou banco de controle peoplebudget). Use para descobrir onde um dado de negocio esta.",
      """
      {"type":"object","properties":{"tenant":{"type":"string","description":"Cliente ou database do tenant, ou peoplebudget para o banco de controle (erros e retornos de integracao e dataload); obrigatorio nos servidores mongodb-<ambiente> (veja product_db_list_tenants)"},"database":{"type":"string","description":"Opcional; sem valor usa o tenant padrao"}}}
      """),
    new NativeMcpTool(
      Find,
      "Consulta documentos de uma colecao do produto. Quase toda pergunta de negocio exige o filtro {\"Active\":true} — Active e soft delete e sem ele o resultado inclui registros excluidos.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Nome da colecao, ex.: Employer"},"filterJson":{"type":"string","description":"Filtro em JSON, ex.: {\"Active\":true}"},"projectionJson":{"type":"string","description":"Projecao em JSON, ex.: {\"Name\":1,\"Status\":1}"},"sortJson":{"type":"string","description":"Ordenacao em JSON, ex.: {\"DateCreated\":-1} para mais recentes primeiro"},"limit":{"type":"integer","description":"Maximo de documentos (padrao 20, teto 200)"},"tenant":{"type":"string","description":"Cliente ou database do tenant, ou peoplebudget para o banco de controle (erros e retornos de integracao e dataload); obrigatorio nos servidores mongodb-<ambiente> (veja product_db_list_tenants)"},"database":{"type":"string"}},"required":["collection"]}
      """),
    new NativeMcpTool(
      Count,
      "Conta documentos de uma colecao do produto. Para perguntas do tipo \"quantos X ativos\", use filterJson {\"Active\":true}.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Nome da colecao, ex.: Employer"},"filterJson":{"type":"string","description":"Filtro em JSON, ex.: {\"Active\":true}"},"tenant":{"type":"string","description":"Cliente ou database do tenant, ou peoplebudget para o banco de controle (erros e retornos de integracao e dataload); obrigatorio nos servidores mongodb-<ambiente> (veja product_db_list_tenants)"},"database":{"type":"string"}},"required":["collection"]}
      """),
    new NativeMcpTool(
      Aggregate,
      "Executa um pipeline de agregacao (juncao com $lookup, totalizacao com $group). SOMENTE estagios de leitura: $out, $merge e $function sao recusados antes de tocar o banco, e um $limit e garantido no fim.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Colecao inicial do pipeline, ex.: Employee"},"pipelineJson":{"type":"string","description":"Pipeline em JSON, ex.: [{\"$match\":{\"Active\":true}},{\"$group\":{\"_id\":\"$EmployerId\",\"total\":{\"$sum\":1}}}]"},"limit":{"type":"integer","description":"Teto de documentos (padrao e maximo 200)"},"tenant":{"type":"string","description":"Cliente ou database do tenant, ou peoplebudget para o banco de controle (erros e retornos de integracao e dataload); obrigatorio nos servidores mongodb-<ambiente> (veja product_db_list_tenants)"},"database":{"type":"string"}},"required":["collection","pipelineJson"]}
      """),
    new NativeMcpTool(
      Explain,
      "Plano de execucao de uma consulta, SEM traze-la de volta. Diz se houve varredura de colecao (COLLSCAN) ou uso de indice (IXSCAN), quantos documentos foram examinados e quantos sobraram. Use ANTES de recomendar indice: sem o plano, a recomendacao e chute.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Nome da colecao"},"filterJson":{"type":"string","description":"Filtro em JSON cujo plano se quer avaliar"},"sortJson":{"type":"string","description":"Ordenacao em JSON, quando a consulta ordena"},"tenant":{"type":"string","description":"Cliente ou database do tenant, ou peoplebudget para o banco de controle (erros e retornos de integracao e dataload); obrigatorio nos servidores mongodb-<ambiente> (veja product_db_list_tenants)"},"database":{"type":"string"}},"required":["collection"]}
      """),
    new NativeMcpTool(
      Indexes,
      "Indices com especificacao completa e uso observado no no e janela informados. Zero acessos nao prova inutilidade nem autoriza remocao; considerar unique, TTL, sparse, parcial, collation e outros workloads.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Nome da colecao"},"tenant":{"type":"string","description":"Cliente ou database do tenant, ou peoplebudget para o banco de controle (erros e retornos de integracao e dataload); obrigatorio nos servidores mongodb-<ambiente> (veja product_db_list_tenants)"},"database":{"type":"string"}},"required":["collection"]}
      """),
    new NativeMcpTool(
      Stats,
      "Volume e tamanho da colecao. A mesma consulta que e irrelevante em 9 documentos derruba a resposta em 818 mil, entao otimizar sem saber o volume e chute.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Nome da colecao"},"tenant":{"type":"string","description":"Cliente ou database do tenant, ou peoplebudget para o banco de controle (erros e retornos de integracao e dataload); obrigatorio nos servidores mongodb-<ambiente> (veja product_db_list_tenants)"},"database":{"type":"string"}},"required":["collection"]}
      """),
  ];

  private readonly IProductDatabaseReadService _productRead;
  private readonly NativeMcpInvocationContext? _context;
  private readonly IProductDatabaseEnvironments? _environments;

  public ProductDatabaseReadMcpToolSet(
    IProductDatabaseReadService productRead,
    NativeMcpInvocationContext? context = null,
    IProductDatabaseEnvironments? environments = null)
  {
    _productRead = productRead;
    _context = context;
    _environments = environments;
  }

  public IReadOnlyList<NativeMcpTool> Tools => Catalog;

  public bool Handles(string toolName)
    => Catalog.Any(tool => string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase));

  public async Task<string> InvokeAsync(
    string toolName,
    IReadOnlyDictionary<string, object> arguments,
    CancellationToken ct = default)
  {
    var environment = _context?.Server?.Variable(ProductDatabaseTools.EnvironmentVariable);
    if (environment is null)
    {
      if (string.Equals(toolName, ListTenants, StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException($"{ListTenants} so existe nos servidores de banco por ambiente (mongodb-<ambiente>).");
      return await RunAsync(_productRead, toolName, NativeMcpArguments.Optional(arguments, "database"), arguments, ct);
    }

    if (_environments is null || _context!.Server!.ProjectId is not Guid projectId)
      throw new InvalidOperationException($"O servidor '{_context!.Server!.Name}' nao pertence a um projeto.");

    var session = await _environments.OpenAsync(projectId, environment, ct);
    if (string.Equals(toolName, ListTenants, StringComparison.OrdinalIgnoreCase))
      return Serialize(TenantList(session, arguments));

    var requested = NativeMcpArguments.Optional(arguments, "tenant") ?? NativeMcpArguments.Optional(arguments, "database");
    if (session.IsControlDatabase(requested))
    {
      var control = JsonNode.Parse(await RunAsync(session.Reader, toolName, session.ControlDatabase, arguments, ct))!.AsObject();
      control["environment"] = session.Environment;
      control["tenant"] = $"(banco de controle {session.ControlDatabase})";
      return control.ToJsonString(JsonOptions);
    }

    var tenant = session.ResolveTenant(requested);
    var output = JsonNode.Parse(await RunAsync(session.Reader, toolName, tenant.Database, arguments, ct))!.AsObject();
    output["environment"] = session.Environment;
    output["tenant"] = tenant.ClientName;
    return output.ToJsonString(JsonOptions);
  }

  private static object TenantList(ProductDatabaseSession session, IReadOnlyDictionary<string, object> arguments)
  {
    var search = NativeMcpArguments.Optional(arguments, "search");
    var includeInactive = NativeMcpArguments.OptionalBool(arguments, "includeInactive", false);
    var tenants = session.Tenants
      .Where(t => includeInactive || t.IsActive)
      .Where(t => search is null
        || t.ClientName.Contains(search, StringComparison.OrdinalIgnoreCase)
        || (t.SmallName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
        || t.Database.Contains(search, StringComparison.OrdinalIgnoreCase))
      .ToList();

    return new
    {
      operation = "list_tenants",
      environment = session.Environment,
      controlDatabase = session.ControlDatabase,
      controlDatabaseHint = session.ControlDatabase is null ? null
        : $"Informe tenant='{session.ControlDatabase}' para ler o banco de controle (TenantInformation, IntegrationError, "
          + "HRPlatformIntegrationError, IntegrationFormulatorError: erros e retornos de integracao e dataload).",
      count = tenants.Count,
      tenants = tenants.Select(t => new { client = t.ClientName, smallName = t.SmallName, database = t.Database, active = t.IsActive })
    };
  }

  private async Task<string> RunAsync(
    IProductDatabaseReadService reader,
    string toolName,
    string? database,
    IReadOnlyDictionary<string, object> arguments,
    CancellationToken ct)
  {
    switch (toolName)
    {
      case ProductDatabaseTools.ExplainQuery:
        return await reader.ExplainQueryAsync(new ProductExplainRequest(
          NativeMcpArguments.Required(arguments, "collection"), database,
          NativeMcpArguments.Optional(arguments, "filterJson"), NativeMcpArguments.Optional(arguments, "sortJson"),
          NativeMcpArguments.Optional(arguments, "projectionJson"), NativeMcpArguments.Optional(arguments, "pipelineJson"),
          NativeMcpArguments.OptionalInt(arguments, "limit", 0) is > 0 and var limit ? limit : null,
          NativeMcpArguments.OptionalInt(arguments, "skip", -1) is >= 0 and var skip ? skip : null,
          NativeMcpArguments.Optional(arguments, "collationJson"), NativeMcpArguments.Optional(arguments, "hintJson"),
          NativeMcpArguments.OptionalBool(arguments, "executionStats", false)), ct);
      case ListCollections:
      {
        var result = await reader.ListCollectionsAsync(database, ct);
        return Serialize(new
        {
          operation = "list_collections",
          database = result.Query.Database,
          count = result.Collections.Count,
          collections = result.Collections,
          query = Describe(result.Query)
        });
      }

      case Find:
      {
        var result = await reader.FindAsync(
          NativeMcpArguments.Required(arguments, "collection"),
          database,
          NativeMcpArguments.Optional(arguments, "filterJson"),
          NativeMcpArguments.Optional(arguments, "projectionJson"),
          NativeMcpArguments.Optional(arguments, "sortJson"),
          NativeMcpArguments.OptionalInt(arguments, "limit", 20),
          ct);

        return Serialize(new
        {
          operation = "find",
          database = result.Query.Database,
          collection = result.Collection,
          count = result.Documents.Count,
          documents = result.Documents,
          query = Describe(result.Query)
        });
      }

      case Count:
      {
        var result = await reader.CountAsync(
          NativeMcpArguments.Required(arguments, "collection"),
          database,
          NativeMcpArguments.Optional(arguments, "filterJson"),
          ct);

        return Serialize(new
        {
          operation = "count",
          database = result.Query.Database,
          collection = result.Collection,
          count = result.Count,
          query = Describe(result.Query)
        });
      }

      case Aggregate:
      {
        var result = await reader.AggregateAsync(
          NativeMcpArguments.Required(arguments, "collection"),
          NativeMcpArguments.Required(arguments, "pipelineJson"),
          database,
          NativeMcpArguments.OptionalInt(arguments, "limit", 0) is var raw && raw > 0 ? raw : null,
          ct);

        return Serialize(new
        {
          operation = "aggregate",
          database = result.Query.Database,
          collection = result.Collection,
          count = result.Documents.Count,
          documents = result.Documents,
          query = Describe(result.Query)
        });
      }

      case Explain:
      {
        var result = await reader.ExplainAsync(
          NativeMcpArguments.Required(arguments, "collection"),
          database,
          NativeMcpArguments.Optional(arguments, "filterJson"),
          NativeMcpArguments.Optional(arguments, "sortJson"),
          ct);

        return Serialize(new
        {
          operation = "explain",
          database = result.Query.Database,
          collection = result.Collection,
          stage = result.Stage,
          indexName = result.IndexName,
          documentsExamined = result.DocumentsExamined,
          documentsReturned = result.DocumentsReturned,
          elapsedMs = result.ElapsedMs,
          suggestsMissingIndex = result.SuggestsMissingIndex,
          query = Describe(result.Query)
        });
      }

      case Indexes:
      {
        var result = await reader.GetIndexesAsync(
          NativeMcpArguments.Required(arguments, "collection"), database, ct);

        return Serialize(new
        {
          operation = "indexes",
          database = result.Query.Database,
          collection = result.Collection,
          count = result.Indexes.Count,
          indexes = result.Indexes.Select(index => new
          {
            index.Name,
            keys = index.KeysJson,
            index.IsUnique,
            index.Accesses,
            noObservedAccess = index.Accesses == 0,
            index.SpecificationJson,
            index.AccessesSince,
            index.ObservedNode
          }),
          query = Describe(result.Query)
        });
      }

      case Stats:
      {
        var result = await reader.GetStatsAsync(
          NativeMcpArguments.Required(arguments, "collection"), database, ct);

        return Serialize(new
        {
          operation = "stats",
          database = result.Query.Database,
          collection = result.Collection,
          documentCount = result.DocumentCount,
          storageSizeBytes = result.StorageSizeBytes,
          totalIndexSizeBytes = result.TotalIndexSizeBytes,
          indexCount = result.IndexCount,
          query = Describe(result.Query)
        });
      }

      default:
        throw new ArgumentException($"Tool '{toolName}' nao pertence ao conjunto de leitura do produto.");
    }
  }

  private static object Describe(ProductDatabaseQuery query) => new
  {
    database = query.Database,
    collection = query.Collection,
    operation = query.Operation,
    filterJson = query.FilterJson,
    projectionJson = query.ProjectionJson,
    pipelineJson = query.PipelineJson,
    limit = query.Limit,
    mongoShell = query.ToMongoShell()
  };

  private static string Serialize(object payload) => JsonSerializer.Serialize(payload, JsonOptions);
}

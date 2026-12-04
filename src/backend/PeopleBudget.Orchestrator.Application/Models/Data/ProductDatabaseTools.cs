namespace PeopleBudget.Orchestrator.Application.Models.Data;

/// <summary>
/// Tools de leitura do banco do produto. O mesmo conjunto serve o servidor proprio do
/// orquestrador e os servidores por ambiente (<c>mongodb-dev</c>, <c>mongodb-prod</c>); o cadastro
/// de cada ambiente lista estas tools, e e o servidor chamado que decide qual banco e lido.
/// </summary>
public static class ProductDatabaseTools
{
  public const string ListTenants = "product_db_list_tenants";
  public const string ListCollections = "product_db_list_collections";
  public const string Find = "product_db_find";
  public const string Count = "product_db_count";
  public const string Aggregate = "product_db_aggregate";
  public const string Explain = "product_db_explain";
  public const string ExplainQuery = "product_db_explain_query";
  public const string Indexes = "product_db_indexes";
  public const string Stats = "product_db_stats";

  /// <summary>Chave, no ambiente do cadastro do servidor MCP, que diz de qual ambiente ele le.</summary>
  public const string EnvironmentVariable = "PRODUCT_DB_ENVIRONMENT";

  /// <summary>Servidor de banco por ambiente: tem a chave do ambiente no cadastro. Ele so serve as
  /// tools de banco; o proprio do orquestrador serve as demais.</summary>
  public static bool IsEnvironmentServer(IReadOnlyDictionary<string, string>? environment)
    => environment is not null
       && environment.TryGetValue(EnvironmentVariable, out var value)
       && !string.IsNullOrWhiteSpace(value);

  /// <summary>A tool cabe no servidor? O de ambiente so recebe as tools de banco por ambiente; o
  /// proprio nao recebe a lista de tenants nem os scripts, que so existem por ambiente.</summary>
  public static bool BelongsTo(string toolName, IReadOnlyDictionary<string, string>? serverEnvironment)
    => IsEnvironmentServer(serverEnvironment)
      ? PerEnvironment.Any(t => string.Equals(t.Name, toolName, StringComparison.OrdinalIgnoreCase))
      : !string.Equals(toolName, ListTenants, StringComparison.OrdinalIgnoreCase) && !DbScriptTools.IsScriptTool(toolName);

  /// <summary>Tools cadastradas em cada servidor de ambiente, com a descricao do catalogo.</summary>
  public static readonly IReadOnlyList<(string Name, string Description)> PerEnvironment =
  [
    (ListTenants, "Lista os tenants (clientes) do ambiente: nome do cliente e database"),
    (ListCollections, "Lista as colecoes do tenant"),
    (Find, "Consulta documentos de uma colecao do tenant"),
    (Count, "Conta documentos de uma colecao do tenant"),
    (Aggregate, "Pipeline de agregacao somente leitura no tenant"),
    (Explain, "Plano de execucao de uma consulta no tenant"),
    (ExplainQuery, "Plano completo de find ou pipeline sem alterar o shape; queryPlanner por padrao"),
    (Indexes, "Indices da colecao e o uso de cada um"),
    (Stats, "Volume e tamanho da colecao"),
    (DbScriptTools.List, "Lista os scripts de banco cadastrados no Portal"),
    (DbScriptTools.Get, "Detalha um script de banco: parametros e passos"),
    (DbScriptTools.Run, "Executa um script de banco em background (extracao CSV, dry-run ou apply)"),
    (DbScriptTools.Wait, "Aguarda o proximo multiplo de 5% da execucao do script"),
    (DbScriptTools.Cancel, "Cancela a execucao de um script"),
  ];
}

/// <summary>Tools dos scripts de banco cadastrados no Portal. Servidas so pelos servidores por
/// ambiente: o ambiente da execucao e o do servidor chamado.</summary>
public static class DbScriptTools
{
  public const string List = "db_script_list";
  public const string Get = "db_script_get";
  public const string Run = "db_script_run";
  public const string Wait = "db_script_run_wait";
  public const string Cancel = "db_script_run_cancel";

  public static bool IsScriptTool(string toolName)
    => toolName.StartsWith("db_script_", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Tenant do produto num ambiente, lido de <c>TenantInformation</c>.</summary>
/// <param name="ClientName">Nome do cliente (<c>RACAuthInformation.Name</c>).</param>
/// <param name="SmallName">Nome curto (<c>RACAuthInformation.SmallName</c>).</param>
/// <param name="Database">Database do tenant (<c>DataBaseName</c>).</param>
/// <param name="IsActive">Tenant ativo no produto.</param>
public sealed record ProductDatabaseTenant(string ClientName, string? SmallName, string Database, bool IsActive);

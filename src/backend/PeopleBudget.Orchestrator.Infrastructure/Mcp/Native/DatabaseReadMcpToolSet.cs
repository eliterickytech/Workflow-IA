using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Leitura read-only do banco do orquestrador exposta como tools proprias (RIC-228).
///
/// O conjunto NAO abre conexao com o Mongo: ele delega para
/// <see cref="IOrchestratorDatabaseReadService"/>, que ja e a unica implementacao
/// de leitura e ja aplica o bloqueio de colecoes sensiveis. A distincao importa —
/// o repositorio tem conexao porque precisa persistir; expor um MCP e outra coisa,
/// e as duas nao podem virar a mesma peca.
/// </summary>
public sealed class DatabaseReadMcpToolSet : INativeMcpToolSet
{
  private const string ListCollections = "orchestrator_db_read_list_collections";
  private const string Find = "orchestrator_db_read_find";
  private const string Count = "orchestrator_db_read_count";

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new NativeMcpTool(
      ListCollections,
      "Lista as colecoes acessiveis do banco do orquestrador. Colecoes sensiveis nao aparecem.",
      """
      {"type":"object","properties":{}}
      """),
    new NativeMcpTool(
      Find,
      "Consulta documentos de uma colecao permitida do orquestrador, com filtro, projecao e limite opcionais.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Nome da colecao"},"filterJson":{"type":"string","description":"Filtro em JSON (ex.: {\"name\":\"jira\"})"},"projectionJson":{"type":"string","description":"Projecao em JSON (ex.: {\"name\":1})"},"limit":{"type":"integer","description":"Maximo de documentos (padrao 20)"}},"required":["collection"]}
      """),
    new NativeMcpTool(
      Count,
      "Conta documentos de uma colecao permitida do orquestrador, com filtro opcional.",
      """
      {"type":"object","properties":{"collection":{"type":"string","description":"Nome da colecao"},"filterJson":{"type":"string","description":"Filtro em JSON"}},"required":["collection"]}
      """),
  ];

  private readonly IOrchestratorDatabaseReadService _databaseRead;

  public DatabaseReadMcpToolSet(IOrchestratorDatabaseReadService databaseRead) => _databaseRead = databaseRead;

  public IReadOnlyList<NativeMcpTool> Tools => Catalog;

  public bool Handles(string toolName)
    => Catalog.Any(tool => string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase));

  public async Task<string> InvokeAsync(
    string toolName,
    IReadOnlyDictionary<string, object> arguments,
    CancellationToken ct = default)
  {
    switch (toolName)
    {
      case ListCollections:
      {
        var collections = await _databaseRead.ListCollectionsAsync(ct);
        return Serialize(new { operation = "list_collections", collections });
      }

      case Find:
      {
        var result = await _databaseRead.FindAsync(
          NativeMcpArguments.Required(arguments, "collection"),
          NativeMcpArguments.Optional(arguments, "filterJson"),
          NativeMcpArguments.Optional(arguments, "projectionJson"),
          NativeMcpArguments.OptionalInt(arguments, "limit", 20),
          ct);

        return Serialize(new
        {
          operation = "find",
          collection = result.Collection,
          count = result.Documents.Count,
          documents = result.Documents
        });
      }

      case Count:
      {
        var collection = NativeMcpArguments.Required(arguments, "collection");
        var count = await _databaseRead.CountAsync(
          collection,
          NativeMcpArguments.Optional(arguments, "filterJson"),
          ct);

        return Serialize(new { operation = "count", collection, count });
      }

      default:
        throw new ArgumentException($"Tool '{toolName}' nao pertence ao conjunto de leitura de banco.");
    }
  }

  private static string Serialize(object payload) => JsonSerializer.Serialize(payload, JsonOptions);
}

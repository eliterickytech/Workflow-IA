using PeopleBudget.Orchestrator.Application.Interfaces.Data;
namespace PeopleBudget.Orchestrator.Application.Models.Data;

/// <summary>
/// A consulta que foi de fato executada. Existe para a resposta poder mostrar ao
/// usuario o "Veja a consulta" — sem isso o numero chega sem como conferir, e a
/// diferenca entre 21 e 19 (filtrar ou nao <c>Active</c>) fica invisivel.
/// </summary>
public sealed record ProductDatabaseQuery(
  string Database,
  string Operation,
  string? Collection = null,
  string? FilterJson = null,
  string? ProjectionJson = null,
  string? SortJson = null,
  int? Limit = null,
  /// <summary>Pipeline efetivamente executado, ja com o <c>$limit</c> garantido. So na
  /// operacao `aggregate`. Vai para o "Veja a consulta" como o resto: mostrar o
  /// pipeline que o modelo propos, e nao o que rodou, exibiria uma consulta diferente
  /// da executada.</summary>
  string? PipelineJson = null)
{
  /// <summary>Renderiza a consulta no formato do mongosh, copiavel para conferencia
  /// no Studio 3T ou no shell. Inclui projecao, ordenacao e limite — omitir qualquer
  /// um faria a consulta exibida diferir da que rodou, que e pior que nao mostrar.</summary>
  public string ToMongoShell()
  {
    var filter = string.IsNullOrWhiteSpace(FilterJson) ? "{}" : FilterJson;

    return Operation switch
    {
      "list_collections" => "db.getCollectionNames()",
      "count" => $"db.{Collection}.countDocuments({filter})",
      "find" => $"db.{Collection}.find({filter}{Projection()}){SortSuffix()}{LimitSuffix()}",
      "aggregate" => $"db.{Collection}.aggregate({PipelineJson ?? "[]"})",
      "explain" => $"db.{Collection}.find({filter}){SortSuffix()}.explain('executionStats')",
      "indexes" => $"db.{Collection}.aggregate([{{ $indexStats: {{}} }}])",
      "stats" => $"db.{Collection}.stats()",
      _ => $"db.{Collection}.find({filter})"
    };
  }

  private string Projection()
    => string.IsNullOrWhiteSpace(ProjectionJson) ? string.Empty : $", {ProjectionJson}";

  private string SortSuffix()
    => string.IsNullOrWhiteSpace(SortJson) ? string.Empty : $".sort({SortJson})";

  private string LimitSuffix()
    => Limit is { } limit ? $".limit({limit})" : string.Empty;
}

public sealed record ProductDatabaseCollectionsResult(
  IReadOnlyList<string> Collections,
  ProductDatabaseQuery Query);

public sealed record ProductDatabaseFindResult(
  string Collection,
  IReadOnlyList<string> Documents,
  ProductDatabaseQuery Query,
  IReadOnlyList<IReadOnlyDictionary<string, string>>? Rows = null);

public sealed record ProductDatabaseCountResult(
  string Collection,
  long Count,
  ProductDatabaseQuery Query);

/// <summary>Resultado de um pipeline de agregacao. Mesma forma do `find`: documentos
/// crus para o modelo e linhas legiveis para a tela.</summary>
public sealed record ProductDatabaseAggregateResult(
  string Collection,
  IReadOnlyList<string> Documents,
  ProductDatabaseQuery Query,
  IReadOnlyList<IReadOnlyDictionary<string, string>>? Rows = null);

/// <summary>
/// Plano de execucao, ja destilado. O JSON cru do <c>explain</c> tem centenas de linhas
/// e nao cabe num prompt; o que decide uma recomendacao de indice sao estes campos.
/// </summary>
/// <param name="Stage">Estagio vencedor: <c>COLLSCAN</c> (varredura) ou <c>IXSCAN</c>.</param>
/// <param name="IndexName">Indice escolhido, quando houve.</param>
/// <param name="DocumentsExamined">Documentos lidos para responder.</param>
/// <param name="DocumentsReturned">Documentos que sobraram apos o filtro.</param>
/// <param name="ElapsedMs">Tempo do plano no servidor.</param>
/// <param name="RawJson">Plano completo, para quem quiser conferir.</param>
public sealed record ProductDatabaseExplainResult(
  string Collection,
  string Stage,
  string? IndexName,
  long DocumentsExamined,
  long DocumentsReturned,
  int ElapsedMs,
  string RawJson,
  ProductDatabaseQuery Query)
{
  /// <summary>
  /// Varredura de colecao com filtro que descarta quase tudo e o padrao classico de
  /// indice faltando. A razao importa mais que o valor absoluto: examinar 800 mil para
  /// devolver 12 e desperdicio, examinar 12 para devolver 12 e o ideal.
  /// </summary>
  public bool SuggestsMissingIndex
    => Stage.Equals("COLLSCAN", StringComparison.OrdinalIgnoreCase)
       && DocumentsExamined > 1000
       && DocumentsExamined > DocumentsReturned * 10;
}

/// <summary>Indices declarados e o uso de cada um.</summary>
public sealed record ProductDatabaseIndexesResult(
  string Collection,
  IReadOnlyList<ProductDatabaseIndex> Indexes,
  ProductDatabaseQuery Query);

/// <param name="Accesses">Acessos na janela e no observados. Zero nao prova que o indice pode ser removido.</param>
public sealed record ProductDatabaseIndex(
  string Name,
  string KeysJson,
  bool IsUnique,
  long? Accesses,
  string? SpecificationJson = null,
  DateTime? AccessesSince = null,
  string? ObservedNode = null);

public sealed record ProductExplainRequest(string Collection, string? Database = null,
  string? FilterJson = null, string? SortJson = null, string? ProjectionJson = null,
  string? PipelineJson = null, int? Limit = null, int? Skip = null,
  string? CollationJson = null, string? HintJson = null, bool ExecutionStats = false);

/// <summary>Volume e tamanho da colecao.</summary>
public sealed record ProductDatabaseStatsResult(
  string Collection,
  long DocumentCount,
  long StorageSizeBytes,
  long TotalIndexSizeBytes,
  int IndexCount,
  ProductDatabaseQuery Query);

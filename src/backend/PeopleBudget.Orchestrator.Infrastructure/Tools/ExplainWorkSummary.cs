using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.Infrastructure.Tools;

/// <summary>
/// Resumo do explain <c>executionStats</c>: documentos e chaves examinados, nReturned, estagio de
/// leitura vencedor e indice. Fonte unica para o <c>product_db_explain</c> e para as capturas da
/// revisao MongoDB (<c>mongo_review_capture</c>), que executam o plano pelo
/// <see cref="ProductDatabaseReadService.ExplainQueryAsync"/>.
///
/// <para>Formatos aceitos: find (<c>executionStats</c> na raiz), aggregate com pushdown completo
/// (idem) e aggregate classico (<c>stages[0].$cursor</c>). O estagio vem da arvore de execucao; se ela
/// for do motor SBE (sem nomes classicos), do <c>queryPlanner.winningPlan</c>.</para>
/// </summary>
public static class ExplainWorkSummary
{
  /// <summary>Estagios que de fato leem do disco/indice.</summary>
  private static readonly string[] AccessStages =
    ["COLLSCAN", "IXSCAN", "IDHACK", "COUNT_SCAN", "DISTINCT_SCAN", "EXPRESS_IXSCAN", "EXPRESS_CLUSTERED_IXSCAN", "CLUSTERED_IXSCAN", "TEXT_MATCH", "GEO_NEAR_2DSPHERE", "EOF"];

  /// <summary>Le o resultado bruto do comando explain.</summary>
  /// <param name="raw">Documento devolvido pelo servidor.</param>
  public static MongoExplainWork Summarize(BsonDocument raw)
  {
    var root = raw.GetValue("stages", BsonNull.Value) is BsonArray { Count: > 0 } stages
      && stages[0] is BsonDocument first && first.GetValue("$cursor", BsonNull.Value) is BsonDocument cursor
      ? cursor : raw;
    var stats = root.GetValue("executionStats", BsonNull.Value) as BsonDocument ?? new BsonDocument();
    var nodes = new List<BsonDocument>();
    if (stats.GetValue("executionStages", BsonNull.Value) is BsonDocument execution) Collect(execution, nodes);
    if (!nodes.Any(IsAccess) && root.GetValue("queryPlanner", BsonNull.Value) is BsonDocument planner
      && planner.GetValue("winningPlan", BsonNull.Value) is BsonDocument winning)
      Collect(winning.GetValue("queryPlan", BsonNull.Value) as BsonDocument ?? winning, nodes);
    var access = nodes.Where(IsAccess).ToList();
    var stage = access.FirstOrDefault(n => n["stage"].AsString == "COLLSCAN") ?? access.FirstOrDefault() ?? nodes.LastOrDefault();
    var index = nodes.Select(n => n.GetValue("indexName", BsonNull.Value)).OfType<BsonString>().FirstOrDefault()?.Value;
    return new MongoExplainWork(
      Number(stats, "totalDocsExamined"), Number(stats, "totalKeysExamined"), Number(stats, "nReturned"),
      stage?.GetValue("stage", "DESCONHECIDO").AsString ?? "DESCONHECIDO", index);
  }

  /// <summary>Le o JSON (Relaxed Extended JSON) devolvido por <c>product_db_explain_query</c>.</summary>
  public static MongoExplainWork Summarize(string json) => Summarize(BsonDocument.Parse(json));

  private static bool IsAccess(BsonDocument node)
    => node.GetValue("stage", BsonNull.Value) is BsonString s && AccessStages.Contains(s.Value);

  /// <summary>Percorre a arvore em profundidade: inputStage, inputStages e os ramos de planos compostos.</summary>
  private static void Collect(BsonDocument node, List<BsonDocument> into)
  {
    into.Add(node);
    foreach (var key in new[] { "inputStage", "outerStage", "innerStage", "thenStage", "elseStage" })
      if (node.GetValue(key, BsonNull.Value) is BsonDocument child) Collect(child, into);
    if (node.GetValue("inputStages", BsonNull.Value) is BsonArray children)
      foreach (var child in children.OfType<BsonDocument>()) Collect(child, into);
  }

  private static long Number(BsonDocument doc, string key)
    => doc.GetValue(key, BsonNull.Value) is { IsNumeric: true } value ? value.ToInt64() : 0;
}

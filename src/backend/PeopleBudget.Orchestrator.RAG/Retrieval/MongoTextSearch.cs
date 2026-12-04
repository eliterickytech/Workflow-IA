using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

/// <summary>
/// Busca por palavra-chave (regex case-insensitive) sobre as colecoes RAG, sem
/// embeddings/OpenAI. Cada termo (>=3 chars) e casado em content/title/source;
/// o score pondera match em titulo/fonte (x2) vs conteudo (x1), normalizado.
/// </summary>
public class MongoTextSearch : IRagTextSearch
{
  private readonly IMongoDatabase _db;
  private readonly IRagQueryLogger _queryLogger;
  private readonly IRagProjectScopeResolver? _scopeResolver;

  public MongoTextSearch(IMongoDatabase db, IRagQueryLogger queryLogger, IRagProjectScopeResolver? scopeResolver = null)
  {
    _db = db;
    _queryLogger = queryLogger;
    _scopeResolver = scopeResolver;
  }

  private static readonly (ERAGDocumentType Type, string Collection, string Lane)[] Lanes =
  {
    (ERAGDocumentType.Documentation, "rag_documents", "Documentacao"),
    (ERAGDocumentType.Memory, "rag_execution_memories", "Memoria"),
  };

  public async Task<IReadOnlyList<KeywordKnowledgeHit>> SearchAsync(
    string query, ERAGDocumentType? mode, int topK = 6, CancellationToken ct = default)
  {
    var terms = Tokenize(query);
    if (terms.Count == 0) return Array.Empty<KeywordKnowledgeHit>();

    var lanes = mode.HasValue ? Lanes.Where(l => l.Type == mode.Value) : Lanes;
    var all = new List<KeywordKnowledgeHit>();
    var scope = _scopeResolver is null ? null : await _scopeResolver.ResolveAsync(null, ct);

    foreach (var lane in lanes)
    {
      ct.ThrowIfCancellationRequested();
      var termFilters = terms.Select(t =>
      {
        var rx = AccentTolerant(t);
        return Builders<BsonDocument>.Filter.Or(
          Builders<BsonDocument>.Filter.Regex("content", rx),
          Builders<BsonDocument>.Filter.Regex("title", rx),
          Builders<BsonDocument>.Filter.Regex("source", rx));
      });
      var filter = Builders<BsonDocument>.Filter.Or(termFilters);
      var scopeFilter = Builders<BsonDocument>.Filter.Empty;
      if (scope is { AllProjects: false })
      {
        var b = Builders<BsonDocument>.Filter;
        scopeFilter = lane.Type == ERAGDocumentType.Documentation
          ? b.Or(b.In("metadata.projectId", scope.ProjectIds.Select(id => id.ToString())), b.Eq("metadata.shared", "true"))
          : b.AnyIn("projectScope", scope.Slugs);
        filter &= scopeFilter;
      }
      var mongoCollection = _db.GetCollection<BsonDocument>(lane.Collection);

      List<BsonDocument> docs;
      try
      {
        docs = await SearchLaneAsync(mongoCollection, terms, filter, topK, ct, scopeFilter);
      }
      catch (OperationCanceledException) { throw; }
      catch { continue; }

      foreach (var d in docs)
      {
        var content = AsStr(d, "content");
        var srcStr = AsStr(d, "source");
        var titleStr = AsStr(d, "title");
        if (string.IsNullOrWhiteSpace(titleStr)) titleStr = DeriveTitle(srcStr);

        var score = Score(terms, titleStr, srcStr, content);
        if (score <= 0) continue;

        all.Add(new KeywordKnowledgeHit(
          titleStr,
          string.IsNullOrWhiteSpace(srcStr) ? titleStr : srcStr,
          Snippet(content, terms),
          lane.Lane,
          score));
      }
    }

    var top = all.OrderByDescending(h => h.Score).Take(topK).ToList();
    _queryLogger.Log("ask-ai", query, top.Select(h => (h.Source, h.Score)).ToList());
    return top;
  }

  /// <summary>
  /// Busca na lane pelo INDICE DE TEXTO, caindo no regex quando ele nao entrega.
  ///
  /// <para>O regex le a colecao inteira a cada pergunta: medido em 19,5 segundos sobre
  /// os 38.581 pedacos de codigo. O <c>$text</c> usa o indice criado pela M215 e resolve
  /// isso — mas ele casa PALAVRA, com stemming do portugues, enquanto o regex casa
  /// PEDACO de palavra. Sao recalls diferentes: "worktre" acha pelo regex e nao acha
  /// pelo texto.</para>
  ///
  /// <para>Por isso o fallback existe e nao e defensivo demais: ele cobre o caso real de
  /// termo parcial, alem da colecao que ainda nao tenha o indice. O caminho caro so roda
  /// quando o barato volta vazio.</para>
  /// </summary>
  private static async Task<List<BsonDocument>> SearchLaneAsync(
    IMongoCollection<BsonDocument> collection,
    List<string> terms,
    FilterDefinition<BsonDocument> regexFilter,
    int topK,
    CancellationToken ct,
    FilterDefinition<BsonDocument>? scopeFilter = null)
  {
    try
    {
      var text = await collection
        .Find(Builders<BsonDocument>.Filter.Text(string.Join(' ', terms)) & (scopeFilter ?? Builders<BsonDocument>.Filter.Empty))
        .Sort(Builders<BsonDocument>.Sort.MetaTextScore("textScore"))
        .Limit(topK * 4)
        .ToListAsync(ct);

      if (text.Count > 0)
        return text;
    }
    catch (OperationCanceledException) { throw; }
    catch (MongoCommandException) { }

    return await collection.Find(regexFilter).Limit(topK * 4).ToListAsync(ct);
  }

  private static string AsStr(BsonDocument d, string name)
  {
    var v = d.GetValue(name, BsonNull.Value);
    return v.IsBsonNull || v.BsonType != BsonType.String ? string.Empty : v.AsString;
  }

  private static List<string> Tokenize(string query)
    => (query ?? string.Empty)
       .ToLowerInvariant()
       .Split(new[] { ' ', '\t', '\n', '\r', ',', '.', ';', ':', '?', '!', '(', ')', '"', '\'', '/', '\\' },
              StringSplitOptions.RemoveEmptyEntries)
       .Where(t => t.Length >= 3)
       .Distinct()
       .Take(12)
       .ToList();

  private static double Score(List<string> terms, string title, string source, string content)
  {
    var t = RemoveDiacritics(title);
    var s = RemoveDiacritics(source);
    var c = RemoveDiacritics(content);
    double score = 0;
    foreach (var term in terms)
    {
      var nt = RemoveDiacritics(term);
      if (t.Contains(nt) || s.Contains(nt)) score += 2;
      if (c.Contains(nt)) score += 1;
    }
    return Math.Round(score / (terms.Count * 3.0), 4);
  }

  /// <summary>Regex que casa a palavra ignorando acentos (a=aáàâã, e=eéê, c=cç...).</summary>
  private static BsonRegularExpression AccentTolerant(string term)
  {
    var sb = new StringBuilder();
    foreach (var ch in term.ToLowerInvariant())
    {
      sb.Append(ch switch
      {
        'a' => "[aáàâãä]",
        'e' => "[eéèêë]",
        'i' => "[iíìîï]",
        'o' => "[oóòôõö]",
        'u' => "[uúùûü]",
        'c' => "[cç]",
        'n' => "[nñ]",
        _ => Regex.Escape(ch.ToString()),
      });
    }
    return new BsonRegularExpression(sb.ToString(), "i");
  }

  private static string RemoveDiacritics(string text)
  {
    var norm = (text ?? string.Empty).Normalize(NormalizationForm.FormD);
    var sb = new StringBuilder(norm.Length);
    foreach (var c in norm)
      if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
        sb.Append(c);
    return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
  }

  private static string Snippet(string content, List<string> terms)
  {
    if (string.IsNullOrEmpty(content)) return string.Empty;
    var lower = content.ToLowerInvariant();
    var idx = terms.Select(term => lower.IndexOf(term, StringComparison.Ordinal))
                   .Where(i => i >= 0).DefaultIfEmpty(0).Min();
    var start = Math.Max(0, idx - 80);
    var len = Math.Min(300, content.Length - start);
    var snip = content.Substring(start, len).Replace("\r", " ").Replace("\n", " ").Trim();
    return (start > 0 ? "…" : string.Empty) + snip + (start + len < content.Length ? "…" : string.Empty);
  }

  private static string DeriveTitle(string source)
  {
    if (string.IsNullOrWhiteSpace(source)) return "(sem titulo)";
    var name = source.Replace('\\', '/').TrimEnd('/');
    var slash = name.LastIndexOf('/');
    return slash >= 0 && slash < name.Length - 1 ? name.Substring(slash + 1) : name;
  }
}

using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace PeopleBudget.Orchestrator.Infrastructure.Tools;

/// <summary>
/// Valida o pipeline de agregacao ANTES de abrir conexao (RIC-229).
///
/// <para><b>Agregacao fura o read-only se ninguem olhar os estagios.</b> `$out`
/// SOBRESCREVE uma colecao inteira e `$merge` grava o resultado noutra — os dois sao
/// escrita com cara de leitura, no meio de um pipeline que o resto do sistema trata
/// como consulta. Sao o motivo desta classe existir.</para>
///
/// <para><b>Allowlist, nao blocklist.</b> Estagio desconhecido e recusado. Uma lista de
/// proibidos envelhece mal: cada versao do MongoDB acrescenta estagios, e o que ninguem
/// listou passa. Aqui o silencio recusa em vez de permitir.</para>
///
/// <para><b>Teto obrigatorio.</b> Um `$lookup` sem limite sobre `BudgetAllocation`
/// (818 mil documentos) derruba a resposta e o contexto do modelo junto. O
/// <c>$limit</c> e acrescentado no fim quando o pipeline nao trouxe um.</para>
/// </summary>
public static class AggregationStageGuard
{
  /// <summary>
  /// Estagios de LEITURA aceitos. `$lookup` e `$graphLookup` entram porque juncao e
  /// justamente o que a agregacao veio resolver; `$out` e `$merge` nunca entram.
  /// </summary>
  private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
  {
    "$match", "$project", "$group", "$sort", "$limit", "$skip", "$count",
    "$lookup", "$graphLookup", "$unwind", "$addFields", "$set", "$unset",
    "$replaceRoot", "$replaceWith", "$sortByCount", "$bucket", "$bucketAuto",
    "$facet", "$sample", "$densify", "$fill", "$redact", "$setWindowFields", "$unionWith"
  };

  /// <summary>Estagios recusados com motivo proprio: a mensagem generica de
  /// "desconhecido" nao explicaria que aquilo grava.</summary>
  private static readonly IReadOnlyDictionary<string, string> Forbidden =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["$out"] = "O estagio $out SOBRESCREVE a colecao de destino inteira.",
      ["$merge"] = "O estagio $merge GRAVA o resultado numa colecao.",
      ["$function"] = "O estagio $function executa JavaScript no servidor.",
      ["$accumulator"] = "O estagio $accumulator executa JavaScript no servidor.",
      ["$where"] = "O operador $where executa JavaScript no servidor.",
      ["$currentOp"] = "O estagio $currentOp expoe operacoes do cluster inteiro.",
      ["$listSessions"] = "O estagio $listSessions expoe sessoes do cluster.",
      ["$planCacheStats"] = "O estagio $planCacheStats expoe estado interno do servidor."
    };

  /// <summary>Teto de documentos do pipeline, alinhado ao teto do `find`.</summary>
  public const int MaximumLimit = 200;

  /// <summary>
  /// Analisa o pipeline. Devolve os estagios prontos para executar — com
  /// <c>$limit</c> garantido — ou a recusa com o motivo.
  /// </summary>
  public static AggregationPipelineVerdict Inspect(string? pipelineJson, int? limit = null)
  {
    if (string.IsNullOrWhiteSpace(pipelineJson))
      return AggregationPipelineVerdict.Reject("O pipeline de agregacao esta vazio.");

    BsonArray parsed;
    try
    {
      parsed = BsonSerializer.Deserialize<BsonArray>(pipelineJson);
    }
    catch (Exception exception)
    {
      return AggregationPipelineVerdict.Reject($"O pipeline nao e um JSON valido: {exception.Message}");
    }

    if (Validate(parsed) is { } rejection)
      return AggregationPipelineVerdict.Reject(rejection);

    var stages = parsed.Select(element => element.AsBsonDocument).ToList();

    var effectiveLimit = Math.Clamp(limit ?? MaximumLimit, 1, MaximumLimit);

    if (!EndsWithLimitWithin(stages, effectiveLimit))
      stages.Add(new BsonDocument("$limit", effectiveLimit));

    return AggregationPipelineVerdict.Accept(stages);
  }

  /// <summary>
  /// Confere so os estagios, sem acrescentar teto. E o que a extracao dos scripts de banco usa:
  /// ela le tudo em lotes e grava em arquivo, entao o <c>$limit</c> de 200 nao cabe, mas a
  /// allowlist de leitura vale igual. Devolve o motivo da recusa, ou nulo.
  /// </summary>
  public static string? Validate(BsonArray pipeline)
  {
    if (pipeline.Count == 0)
      return "O pipeline de agregacao esta vazio.";

    foreach (var element in pipeline)
    {
      if (element is not BsonDocument stage || stage.ElementCount == 0)
        return "Cada estagio do pipeline deve ser um objeto com um operador.";

      var name = stage.GetElement(0).Name;

      if (Forbidden.TryGetValue(name, out var reason))
        return $"{reason} Este modulo so executa leitura.";

      if (!Allowed.Contains(name))
        return $"Estagio '{name}' nao esta na lista de estagios de leitura permitidos.";

      if (FindNestedForbidden(stage.GetElement(0).Value) is { } nested)
        return $"{Forbidden[nested]} Ele apareceu dentro de '{name}'. Este modulo so executa leitura.";
    }

    return null;
  }

  /// <summary>Motivo da recusa quando o valor (um filtro de escrita, por exemplo) carrega operador
  /// que executa JavaScript ou grava fora do lugar; nulo quando limpo.</summary>
  public static string? ForbiddenOperatorIn(BsonValue value)
    => FindNestedForbidden(value) is { } name ? Forbidden[name] : null;

  /// <summary>Operadores proibidos tambem valem DENTRO de um estagio permitido: um <c>$where</c>
  /// num <c>$match</c>, um <c>$function</c> num <c>$expr</c> ou um <c>$merge</c> no pipeline de um
  /// <c>$lookup</c>/<c>$facet</c> executam codigo ou gravam do mesmo jeito.</summary>
  private static string? FindNestedForbidden(BsonValue value)
  {
    switch (value)
    {
      case BsonDocument document:
        foreach (var element in document)
        {
          if (Forbidden.ContainsKey(element.Name))
            return element.Name;
          if (FindNestedForbidden(element.Value) is { } found)
            return found;
        }
        return null;
      case BsonArray array:
        foreach (var item in array)
          if (FindNestedForbidden(item) is { } found)
            return found;
        return null;
      default:
        return null;
    }
  }

  /// <summary>O teto so e o do usuario quando o <c>$limit</c> dele e o ULTIMO estagio e cabe no
  /// teto. Um <c>$limit</c> antes de um <c>$lookup</c> ou <c>$unwind</c> nao limita o que sai.</summary>
  private static bool EndsWithLimitWithin(IReadOnlyList<BsonDocument> stages, int ceiling)
  {
    var last = stages[^1].GetElement(0);
    return last.Name.Equals("$limit", StringComparison.OrdinalIgnoreCase)
      && last.Value.IsNumeric
      && last.Value.ToInt64() >= 1
      && last.Value.ToInt64() <= ceiling;
  }
}

/// <summary>Resultado da analise. <see cref="Stages"/> nulo significa recusado.</summary>
public sealed record AggregationPipelineVerdict(
  IReadOnlyList<BsonDocument>? Stages,
  string? RejectionReason = null)
{
  public bool Allowed => Stages is not null;

  public static AggregationPipelineVerdict Accept(IReadOnlyList<BsonDocument> stages) => new(stages);

  public static AggregationPipelineVerdict Reject(string reason) => new(null, reason);
}

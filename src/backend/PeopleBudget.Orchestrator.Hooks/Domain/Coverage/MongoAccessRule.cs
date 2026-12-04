using PeopleBudget.Orchestrator.Shared.Git;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>Motivo de uma pendencia da linha de base MongoDB.</summary>
public enum EMongoBaselinePendingKind
{
  /// <summary>Nenhuma revisao MongoDB do repositorio na atividade.</summary>
  ReviewMissing = 0,
  /// <summary>Parecer pendente, bloqueado ou sem chamada confirmada do especialista.</summary>
  ReviewPending = 1,
  /// <summary>Consulta alterada sem captura de linha de base.</summary>
  BaselineMissing = 2,
  /// <summary>Consulta alterada com linha de base, sem captura depois.</summary>
  AfterMissing = 3,
  /// <summary>Capturas antes/depois nao comparaveis (ambiente, cenario ou nReturned diferentes, sem explain).</summary>
  NotComparable = 4,
  /// <summary>A API nao respondeu: a revisao nao foi verificada.</summary>
  Unverifiable = 5,
}

/// <summary>Pendencia da linha de base MongoDB num repositorio.</summary>
/// <param name="Repo">Repositorio.</param>
/// <param name="Kind">Motivo.</param>
/// <param name="Files">Arquivos do diff que alteram acesso ao MongoDB.</param>
/// <param name="Query">Consulta do parecer, quando o motivo e de captura.</param>
/// <param name="Collection">Colecao da consulta.</param>
/// <param name="Scenario">Cenario a capturar.</param>
/// <param name="Detail">Motivo informado pela API.</param>
public sealed record MongoBaselinePending(
  string Repo, EMongoBaselinePendingKind Kind, IReadOnlyList<string> Files,
  string? Query = null, string? Collection = null, string? Scenario = null, string? Detail = null)
{
  /// <summary>Chave estavel para o hash anti-loop.</summary>
  public string Key => $"{Repo}|{Kind}|{Query}|{Scenario}|{Detail}";
}

/// <summary>
/// Regra (PURA) de "o diff alterou acesso ao MongoDB" e das pendencias da linha de base.
///
/// <para>Heuristica, por arquivo alterado contra a base (conteudo atual em disco):</para>
/// <list type="number">
/// <item>So <c>.cs</c> fora de projetos/pastas de teste (<c>*.Tests</c>, <c>tests/</c>, <c>*Tests.cs</c>) e fora de
/// <c>Migrations</c> (indice e dado, nao consulta da aplicacao).</item>
/// <item>Usa o driver diretamente: <c>IMongoCollection</c>, <c>IMongoDatabase</c>, <c>Builders&lt;</c>,
/// <c>FilterDefinition</c>, <c>UpdateDefinition</c>, <c>SortDefinition</c>, <c>ProjectionDefinition</c>,
/// <c>PipelineDefinition</c>, <c>IAggregateFluent</c>, <c>IFindFluent</c>, <c>AsQueryable(</c>; ou</item>
/// <item>e arquivo de repositorio/consulta (pasta ou nome <c>Repository</c>/<c>Repositories</c>/<c>Query</c>/<c>Queries</c>/<c>Dao</c>)
/// e chama operacao de leitura ou agregacao: <c>.Find(</c>, <c>.FindAsync(</c>, <c>.Aggregate(</c>,
/// <c>.CountDocuments</c>, <c>.Distinct(</c>, <c>Filter.</c>.</item>
/// </list>
/// <para>E a mesma fronteira que o MongoReview ja usa para o repositorio (Backend, nao frontend), so
/// que restrita aos arquivos: um diff Backend sem acesso ao MongoDB nao exige linha de base.</para>
/// </summary>
public static class MongoAccessRule
{
  /// <summary>O arquivo alterado mexe em acesso ao MongoDB?</summary>
  /// <param name="path">Caminho relativo ao repositorio, com <c>/</c>.</param>
  /// <param name="content">Conteudo atual; null quando o arquivo foi removido.</param>
  public static bool Touches(string path, string? content)
  {
    return MongoChangeScope.RequiresReview(path, null, content);
  }

  /// <summary>Pendencias do repositorio a partir da situacao devolvida pela API.</summary>
  /// <param name="repo">Repositorio.</param>
  /// <param name="files">Arquivos que alteram acesso ao MongoDB (nao vazio).</param>
  /// <param name="state">Situacao verificada; null quando a API nao respondeu.</param>
  /// <param name="reason">Motivo da API ou da falha.</param>
  /// <param name="gaps">Consultas sem evidencia (Name, Collection, Missing, Scenario, Reason).</param>
  public static IReadOnlyList<MongoBaselinePending> Pendings(string repo, IReadOnlyList<string> files, string? state,
    string reason, IReadOnlyList<(string Name, string Collection, string Missing, string Scenario, string Reason)> gaps)
  {
    if (files.Count == 0) return [];
    return state switch
    {
      null => [new(repo, EMongoBaselinePendingKind.Unverifiable, files, Detail: reason)],
      "no-impact" or "complete" => [],
      "review-missing" => [new(repo, EMongoBaselinePendingKind.ReviewMissing, files)],
      "review-pending" => [new(repo, EMongoBaselinePendingKind.ReviewPending, files, Detail: reason)],
      "captures-incomplete" when gaps.Count > 0 => gaps.Select(g => new MongoBaselinePending(repo, g.Missing switch
        {
          "before" => EMongoBaselinePendingKind.BaselineMissing,
          "after" => EMongoBaselinePendingKind.AfterMissing,
          _ => EMongoBaselinePendingKind.NotComparable,
        }, files, g.Name, g.Collection, g.Scenario, g.Reason)).ToList(),
      _ => [new(repo, EMongoBaselinePendingKind.ReviewPending, files, Detail: $"{state}: {reason}")],
    };
  }
}

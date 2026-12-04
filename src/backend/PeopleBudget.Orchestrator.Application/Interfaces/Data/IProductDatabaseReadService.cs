using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Data;

/// <summary>
/// Leitura read-only da base do PRODUTO (tenant do HR PeopleBudget), separada da
/// leitura do banco do orquestrador (<see cref="IOrchestratorDatabaseReadService"/>).
///
/// Sao servicos distintos de proposito: escopos diferentes, listas de permissao
/// diferentes e riscos diferentes. O cluster Atlas de desenvolvimento hospeda 27
/// databases de tenants — sem uma lista fechada, uma tool de banco no chat leria
/// dado de outro cliente.
/// </summary>
public interface IProductDatabaseReadService
{
  Task<string> ExplainQueryAsync(ProductExplainRequest request, CancellationToken ct = default);
  /// <summary>Databases que este servico aceita. Qualquer outro nome e recusado
  /// ANTES de abrir conexao.</summary>
  IReadOnlyList<string> AllowedDatabases { get; }

  /// <summary>Database usado quando a chamada nao informa um. Com uma unica base
  /// liberada, deixar o modelo adivinhar o nome so cria chance de erro.</summary>
  string DefaultDatabase { get; }

  Task<ProductDatabaseCollectionsResult> ListCollectionsAsync(
    string? database = null,
    CancellationToken ct = default);

  Task<ProductDatabaseFindResult> FindAsync(
    string collection,
    string? database = null,
    string? filterJson = null,
    string? projectionJson = null,
    string? sortJson = null,
    int? limit = null,
    CancellationToken ct = default);

  Task<ProductDatabaseCountResult> CountAsync(
    string collection,
    string? database = null,
    string? filterJson = null,
    CancellationToken ct = default);

  /// <summary>
  /// Pipeline de agregacao — o que permite juncao entre colecoes (<c>$lookup</c>) e
  /// totalizacao (<c>$group</c>), perguntas que `find` e `count` nao alcancam.
  ///
  /// <para>O pipeline passa por allowlist de estagios ANTES de abrir conexao:
  /// <c>$out</c> e <c>$merge</c> gravam, e sao escrita com cara de leitura. O
  /// <c>$limit</c> e garantido no fim, porque um <c>$lookup</c> sem teto sobre
  /// `BudgetAllocation` derruba a resposta.</para>
  /// </summary>
  Task<ProductDatabaseAggregateResult> AggregateAsync(
    string collection,
    string pipelineJson,
    string? database = null,
    int? limit = null,
    CancellationToken ct = default);

  /// <summary>
  /// Plano de execucao da consulta, SEM traze-la de volta. E o que separa "acho que
  /// falta indice" de uma recomendacao com evidencia: o plano diz se houve varredura de
  /// colecao (<c>COLLSCAN</c>) ou uso de indice (<c>IXSCAN</c>), quantos documentos
  /// foram examinados e quantos sobraram.
  ///
  /// <para>Roda em modo <c>executionStats</c>: o Mongo executa o PLANO e devolve as
  /// estatisticas, sem devolver os documentos.</para>
  /// </summary>
  Task<ProductDatabaseExplainResult> ExplainAsync(
    string collection,
    string? database = null,
    string? filterJson = null,
    string? sortJson = null,
    CancellationToken ct = default);

  /// <summary>
  /// Indices da colecao e o uso de cada um (<c>$indexStats</c>).
  ///
  /// Os dois juntos respondem perguntas opostas e igualmente uteis: o que existe, e o
  /// que existe SEM SER USADO. Indice nao usado nao e neutro — ele custa escrita e
  /// espaco em toda gravacao.
  /// </summary>
  Task<ProductDatabaseIndexesResult> GetIndexesAsync(
    string collection,
    string? database = null,
    CancellationToken ct = default);

  /// <summary>
  /// Tamanho e volume da colecao. Sem isso, "otimizar" e chute: a mesma consulta que e
  /// irrelevante em 9 documentos derruba a resposta em 818 mil.
  /// </summary>
  Task<ProductDatabaseStatsResult> GetStatsAsync(
    string collection,
    string? database = null,
    CancellationToken ct = default);
}

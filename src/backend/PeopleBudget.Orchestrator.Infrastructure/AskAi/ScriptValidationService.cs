using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.AskAi;

/// <inheritdoc />
public sealed class ScriptValidationService : IScriptValidationService
{
  /// <summary>Teto de registros da CONFERENCIA. Nao vai para o script entregue.</summary>
  internal const int ValidationLimit = 10;

  /// <summary>
  /// Teto de tempo da conferencia. Dez registros que demoram dois minutos deixam de ser
  /// custo e viram diagnostico: falta indice. Por isso o estouro nao e silencioso —
  /// vira motivo na resposta.
  ///
  /// Implementado como cancelamento do lado do cliente. O <c>maxTimeMS</c> de servidor,
  /// que aborta a operacao no proprio Mongo, entra junto com o `aggregate` (Fase B),
  /// quando a porta de leitura for ampliada — evita mexer na assinatura duas vezes.
  /// </summary>
  internal static readonly TimeSpan ValidationTimeout = TimeSpan.FromMinutes(2);

  private readonly IProductDatabaseReadService _productRead;
  private readonly ILogger<ScriptValidationService> _logger;

  public ScriptValidationService(
    IProductDatabaseReadService productRead,
    ILogger<ScriptValidationService> logger)
  {
    _productRead = productRead;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<QueryValidationResult> ValidateAsync(
    QueryValidationRequest request,
    CancellationToken ct = default)
  {
    var verdict = QueryOperationGuard.Classify(request.Operation);
    if (verdict.Operation is not { } operation)
      return new QueryValidationResult(
        EQueryOperation.Find,
        Passed: false,
        RejectionReason: verdict.RejectionReason,
        Alternative: verdict.Alternative);

    if (string.IsNullOrWhiteSpace(request.Collection))
      return Rejected(operation, "Nenhuma colecao foi informada.");

    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(ValidationTimeout);
    var stopwatch = Stopwatch.StartNew();

    try
    {
      return QueryOperationGuard.IsWrite(operation)
        ? await ValidateSelectorAsync(request, operation, stopwatch, timeout.Token)
        : await ValidateReadAsync(request, operation, stopwatch, timeout.Token);
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      _logger.LogWarning(
        "Validacao da colecao '{Collection}' estourou {Timeout}.",
        request.Collection, ValidationTimeout);

      return Rejected(
        operation,
        $"A consulta passou de {ValidationTimeout.TotalMinutes:0} minutos para trazer apenas "
        + $"{ValidationLimit} registros e foi interrompida. Isso costuma ser falta de indice no "
        + "campo do filtro.",
        stopwatch);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Validacao falhou para a colecao '{Collection}'.", request.Collection);
      return Rejected(operation, $"A consulta nao pode ser executada: {ex.Message}", stopwatch);
    }
  }

  /// <summary>Leitura: roda a query de verdade, limitada. O resultado E a prova.</summary>
  private async Task<QueryValidationResult> ValidateReadAsync(
    QueryValidationRequest request,
    EQueryOperation operation,
    Stopwatch stopwatch,
    CancellationToken ct)
  {
    if (operation == EQueryOperation.Count)
    {
      var counted = await _productRead.CountAsync(request.Collection, null, request.FilterJson, ct);
      return Passed(operation, counted.Count, null, stopwatch);
    }

    if (operation == EQueryOperation.Aggregate)
    {
      var aggregated = await _productRead.AggregateAsync(
        request.Collection, request.PipelineJson ?? string.Empty, null, ValidationLimit, ct);

      return Passed(operation, aggregated.Documents.Count, aggregated.Rows, stopwatch);
    }

    var found = await _productRead.FindAsync(
      request.Collection, null, request.FilterJson, request.ProjectionJson,
      request.SortJson, ValidationLimit, ct);

    return Passed(operation, found.Documents.Count, found.Rows, stopwatch);
  }

  /// <summary>
  /// Escrita: roda o SELETOR, nunca a escrita. A contagem responde "quantos documentos
  /// isso pega" e a amostra mostra QUAIS — as duas perguntas que o usuario precisa
  /// responder antes de descomentar o passo de execucao no Studio 3T.
  /// </summary>
  private async Task<QueryValidationResult> ValidateSelectorAsync(
    QueryValidationRequest request,
    EQueryOperation operation,
    Stopwatch stopwatch,
    CancellationToken ct)
  {
    if (operation == EQueryOperation.Insert)
      return Passed(operation, null, null, stopwatch);

    var counted = await _productRead.CountAsync(request.Collection, null, request.FilterJson, ct);

    var sample = await _productRead.FindAsync(
      request.Collection, null, request.FilterJson, request.ProjectionJson,
      null, ValidationLimit, ct);

    return Passed(operation, counted.Count, sample.Rows, stopwatch);
  }

  private static QueryValidationResult Passed(
    EQueryOperation operation,
    long? affected,
    IReadOnlyList<IReadOnlyDictionary<string, string>>? sample,
    Stopwatch stopwatch)
    => new(operation, Passed: true, affected, sample, (int)stopwatch.ElapsedMilliseconds);

  private static QueryValidationResult Rejected(
    EQueryOperation operation,
    string reason,
    Stopwatch? stopwatch = null)
    => new(
      operation,
      Passed: false,
      ElapsedMs: (int)(stopwatch?.ElapsedMilliseconds ?? 0),
      RejectionReason: reason);
}

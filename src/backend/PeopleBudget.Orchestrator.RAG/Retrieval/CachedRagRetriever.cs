using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

/// <summary>
/// Memoriza o resultado da busca por uma janela curta.
///
/// <para>O contexto do agente e remontado a CADA step, e a consulta usada e sempre a mesma: o
/// nome da atividade. Uma execucao de cinco steps disparava cinco buscas identicas — cinco
/// geracoes de embedding e cinco consultas ao Atlas para devolver os mesmos trechos.</para>
///
/// <para><b>O que isto economiza e latencia e chamada de embedding, nao token.</b> Os trechos
/// continuam entrando no prompt de cada step, porque cada step e uma chamada nova de modelo.</para>
///
/// <para>A escala ficou clara ao medir a DRHORCAMENTO-9532 pela trilha da CLI: a secao de
/// conhecimento ocupa cerca de 434 tokens, contra uma janela que cresce de 53 mil a 481 mil ao
/// longo da execucao — no melhor caso 0,8%, no pior 0,09%. E o consumo total foi 97,97% de
/// releitura de contexto (cache read) contra 0,37% de saida. Nada que se faca ao tamanho do
/// prompt move esse numero: quem manda e quantas vezes o modelo e chamado vezes o tamanho da
/// janela naquele momento. Manter este cache se justifica pela chamada de embedding que ele
/// poupa, nao por token de modelo.</para>
///
/// <para>A janela e curta de proposito. Cache de busca envelhece mal: reindexacao muda o
/// acervo, e servir resultado velho faria o agente trabalhar sobre documentacao que acabou de
/// ser corrigida. Alguns minutos cobrem a duracao tipica de uma execucao sem atravessar uma
/// reindexacao.</para>
/// </summary>
public sealed class CachedRagRetriever(
  IRagRetriever inner,
  IMemoryCache cache,
  ILogger<CachedRagRetriever> logger,
  IRagProjectScopeResolver? scopeResolver = null) : IRagRetriever
{
  /// <summary>Janela de memorizacao. Cobre uma execucao, nao um dia de trabalho.</summary>
  public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

  public async Task<IReadOnlyList<KnowledgeSearchResult>> SearchAsync(
    KnowledgeSearchRequest request,
    CancellationToken ct = default)
  {
    ct.ThrowIfCancellationRequested();
    if (scopeResolver is not null)
    {
      var scope = await scopeResolver.ResolveAsync(request.Projects, ct);
      request = request with { Projects = scope.Slugs };
    }
    if (request.BypassCache)
      return await inner.SearchAsync(request, ct);

    var chave = BuildKey(request);

    if (cache.TryGetValue(chave, out IReadOnlyList<KnowledgeSearchResult>? memorizado)
        && memorizado is not null)
    {
      logger.LogDebug(
        "Busca memorizada reaproveitada: {Hits} trecho(s) para {Query}.",
        memorizado.Count, Encurta(request.Query));
      return memorizado;
    }

    var resultado = await inner.SearchAsync(request, ct);

    cache.Set(chave, resultado, new MemoryCacheEntryOptions
    {
      AbsoluteExpirationRelativeToNow = Window,
      Size = 1
    });

    return resultado;
  }

  /// <summary>
  /// Chave que distingue duas buscas de verdade.
  ///
  /// <para>Inclui o USUARIO porque o acervo e filtrado por permissao: servir a outro usuario o
  /// resultado de quem enxerga mais seria vazamento, nao otimizacao. E inclui os projetos pela
  /// mesma razao — o isolamento por projeto (RIC-95) vale tambem para o que fica em memoria.</para>
  /// </summary>
  /// <param name="request">Requisicao de busca.</param>
  /// <returns>Chave estavel para a mesma busca.</returns>
  private static string BuildKey(KnowledgeSearchRequest request)
    => string.Join('|',
      "rag-search",
      request.Query ?? string.Empty,
      string.Join(',', (request.Projects ?? []).OrderBy(p => p, StringComparer.Ordinal)),
      request.ModuleScope ?? string.Empty,
      request.TopK.ToString(),
      request.DocumentType?.ToString() ?? "all",
      request.UserIdOrEmail ?? string.Empty);

  /// <summary>Corta a consulta para o log nao carregar o prompt inteiro.</summary>
  /// <param name="valor">Texto da consulta.</param>
  /// <returns>Trecho curto para diagnostico.</returns>
  private static string Encurta(string? valor)
    => string.IsNullOrEmpty(valor) ? "(vazia)"
     : valor.Length <= 60 ? valor
     : valor[..60] + "...";
}

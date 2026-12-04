using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.RAG.Retrieval;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Memorizacao da busca (RIC-253).
///
/// <para>O contexto do agente e remontado a cada step com a MESMA consulta — o nome da
/// atividade. Uma execucao de cinco steps disparava cinco buscas identicas.</para>
///
/// <para>O que estes testes protegem nao e so o acerto do cache: e o limite dele. Chave que
/// ignora usuario ou projeto transforma economia em vazamento, porque o acervo e filtrado por
/// permissao e isolado por projeto (RIC-95).</para>
/// </summary>
public class CachedRagRetrieverTests
{
  [Fact]
  public async Task InicioDaAtividadeIgnoraResultadoAntigoDoCache()
  {
    var (cache, real) = Montar();
    var pedido = Pedido();
    await cache.SearchAsync(pedido);
    await cache.SearchAsync(pedido with { BypassCache = true });
    await cache.SearchAsync(pedido with { BypassCache = true });
    Assert.Equal(3, real.Chamadas);
  }
  /// <summary>Retriever que conta quantas vezes foi realmente consultado.</summary>
  private sealed class Contador : IRagRetriever
  {
    public int Chamadas { get; private set; }

    public Task<IReadOnlyList<KnowledgeSearchResult>> SearchAsync(
      KnowledgeSearchRequest request, CancellationToken ct = default)
    {
      Chamadas++;
      return Task.FromResult<IReadOnlyList<KnowledgeSearchResult>>(
      [
        new KnowledgeSearchResult(
          $"trecho para {request.Query}", 0.9, "src/doc.md", EKnowledgeLane.ProjectKnowledge,
          0.9, 1.0, [], [], false)
      ]);
    }
  }

  private static (CachedRagRetriever Cache, Contador Real) Montar()
  {
    var real = new Contador();
    var cache = new CachedRagRetriever(
      real,
      new MemoryCache(new MemoryCacheOptions { SizeLimit = 128 }),
      NullLogger<CachedRagRetriever>.Instance);
    return (cache, real);
  }

  private static KnowledgeSearchRequest Pedido(
    string query = "RIC-1 - titulo",
    string projeto = "proj",
    string? usuario = "dono@x") =>
    new(query, [projeto], ModuleScope: null, TopK: 5,
        DocumentType: ERAGDocumentType.Documentation, UserIdOrEmail: usuario);

  /// <summary>
  /// O caso que motivou tudo: mesma atividade, varios steps, UMA busca.
  /// </summary>
  [Fact]
  public async Task MesmaConsultaEmVariosSteps_ConsultaOMotorUmaVezSo()
  {
    var (cache, real) = Montar();

    for (var step = 0; step < 5; step++)
      await cache.SearchAsync(Pedido());

    Assert.Equal(1, real.Chamadas);
  }

  /// <summary>O resultado memorizado e o mesmo que o motor devolveu — nao uma lista vazia.</summary>
  [Fact]
  public async Task ResultadoMemorizado_EIgualAoOriginal()
  {
    var (cache, _) = Montar();

    var primeiro = await cache.SearchAsync(Pedido());
    var segundo = await cache.SearchAsync(Pedido());

    Assert.Equal(primeiro.Count, segundo.Count);
    Assert.Equal(primeiro[0].Source, segundo[0].Source);
    Assert.Equal(primeiro[0].Content, segundo[0].Content);
  }

  /// <summary>
  /// <b>Usuario diferente NAO reaproveita.</b> O acervo e filtrado por permissao: servir a um
  /// usuario o resultado de quem enxerga mais seria vazamento, nao economia.
  /// </summary>
  [Fact]
  public async Task UsuarioDiferente_NaoReaproveita()
  {
    var (cache, real) = Montar();

    await cache.SearchAsync(Pedido(usuario: "ana@x"));
    await cache.SearchAsync(Pedido(usuario: "bruno@x"));

    Assert.Equal(2, real.Chamadas);
  }

  /// <summary>Projeto diferente tambem nao: o isolamento por projeto vale na memoria.</summary>
  [Fact]
  public async Task ProjetoDiferente_NaoReaproveita()
  {
    var (cache, real) = Montar();

    await cache.SearchAsync(Pedido(projeto: "alpha"));
    await cache.SearchAsync(Pedido(projeto: "beta"));

    Assert.Equal(2, real.Chamadas);
  }

  /// <summary>Consulta diferente e busca diferente — o obvio, que ainda assim precisa valer.</summary>
  [Fact]
  public async Task ConsultaDiferente_NaoReaproveita()
  {
    var (cache, real) = Montar();

    await cache.SearchAsync(Pedido(query: "RIC-1 - titulo"));
    await cache.SearchAsync(Pedido(query: "RIC-2 - outro"));

    Assert.Equal(2, real.Chamadas);
  }

  /// <summary>
  /// A janela e curta de proposito: reindexacao muda o acervo, e servir resultado velho faria
  /// o agente trabalhar sobre documentacao recem-corrigida.
  /// </summary>
  [Fact]
  public void JanelaDeMemorizacao_ECurta()
  {
    Assert.InRange(CachedRagRetriever.Window, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(30));
  }
}

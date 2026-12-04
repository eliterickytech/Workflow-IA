using PeopleBudget.Orchestrator.RAG.Jobs;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Fila dos trabalhos pesados do RAG.
///
/// <para>Reindexar 947 arquivos leva cerca de 10 minutos e vetorizar 9.144 chunks cerca de 40:
/// nenhuma requisicao HTTP espera isso, e antes da fila esses caminhos so existiam na CLI.</para>
/// </summary>
public class RagJobQueueTests
{
  private readonly RagJobQueue _queue = new();

  private static RagJob Novo(
    ERagJobKind kind = ERagJobKind.Reindex, string? usuario = "user-1", bool force = false)
    => new() { Id = Guid.NewGuid(), Kind = kind, UserIdOrEmail = usuario, Force = force };

  [Fact]
  public void Enqueue_PrimeiroTrabalho_EntraNaFila()
  {
    var job = _queue.Enqueue(Novo());

    Assert.Equal(ERagJobStatus.Queued, job.Status);
    Assert.NotNull(_queue.Get(job.Id));
  }

  /// <summary>
  /// Dois cliques no botao da tela, ou dois operadores ao mesmo tempo, precisam receber o MESMO
  /// trabalho. Sem isto a fila acumularia reindexacoes identicas que apenas repetiriam o
  /// trabalho em curso, disputando o mesmo Mongo e a mesma cota de embedding.
  /// </summary>
  [Fact]
  public void Enqueue_MesmoTipoJaEnfileirado_DevolveOQueJaExiste()
  {
    var primeiro = _queue.Enqueue(Novo());
    var segundo = _queue.Enqueue(Novo());

    Assert.Equal(primeiro.Id, segundo.Id);
    Assert.Single(_queue.List());
  }

  /// <summary>Tipos DIFERENTES nao se cancelam: reindexar e vetorizar sao trabalhos distintos e
  /// podem estar pendentes ao mesmo tempo, cada um na sua vez.</summary>
  [Fact]
  public void Enqueue_TiposDiferentes_CoexistemNaFila()
  {
    var reindex = _queue.Enqueue(Novo(ERagJobKind.Reindex));
    var repair = _queue.Enqueue(Novo(ERagJobKind.RepairEmbeddings));

    Assert.NotEqual(reindex.Id, repair.Id);
    Assert.Equal(2, _queue.List().Count);
  }

  /// <summary>Terminado o trabalho, um disparo novo tem de criar outro - senao reindexar duas
  /// vezes no dia devolveria para sempre o resultado da primeira.</summary>
  [Fact]
  public void Enqueue_DepoisDeConcluido_CriaTrabalhoNovo()
  {
    var primeiro = _queue.Enqueue(Novo());
    primeiro.Status = ERagJobStatus.Completed;

    var segundo = _queue.Enqueue(Novo());

    Assert.NotEqual(primeiro.Id, segundo.Id);
  }

  /// <summary>
  /// O usuario que disparou tem de sobreviver no trabalho: a chave de embedding e credencial
  /// pessoal e o runner nao tem requisicao de onde tira-la. Perder esse dado faz o trabalho
  /// rodar sem chave e gravar chunk sem vetor - foi assim que 9.144 chunks ficaram sem embedding.
  /// </summary>
  [Fact]
  public void Enqueue_PreservaOUsuarioQueDisparou()
  {
    var job = _queue.Enqueue(Novo(usuario: "ricardo@totvs.com.br"));

    Assert.Equal("ricardo@totvs.com.br", _queue.Get(job.Id)!.UserIdOrEmail);
  }

  [Fact]
  public void Get_IdDesconhecido_DevolveNulo()
    => Assert.Null(_queue.Get(Guid.NewGuid()));

  [Fact]
  public async Task DequeueAsync_EntregaOTrabalhoEnfileirado()
  {
    var enfileirado = _queue.Enqueue(Novo());

    var recebido = await _queue.DequeueAsync(CancellationToken.None);

    Assert.Equal(enfileirado.Id, recebido.Id);
  }

  /// <summary>O historico e curto de proposito: interessa o que esta em curso e os ultimos
  /// resultados, nao toda reindexacao desde que o processo subiu. Trabalho ATIVO nunca e
  /// descartado na poda.</summary>
  [Fact]
  public void List_HistoricoLongo_DescartaConcluidosEPreservaAtivos()
  {
    for (var i = 0; i < 30; i++)
    {
      var job = _queue.Enqueue(Novo(ERagJobKind.Reindex));
      job.Status = ERagJobStatus.Completed;
    }

    var ativo = _queue.Enqueue(Novo(ERagJobKind.RepairEmbeddings));

    Assert.True(_queue.List().Count <= 21, "o historico deveria ter sido podado");
    Assert.NotNull(_queue.Get(ativo.Id));
  }
}

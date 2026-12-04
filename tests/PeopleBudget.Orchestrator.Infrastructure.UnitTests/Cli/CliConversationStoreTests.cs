using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Memoria das conversas de CLI por execucao (RIC-66): quem abre, quem retoma e o que a
/// conversa ja recebeu.
/// </summary>
public class CliConversationStoreTests
{
  private readonly CliConversationStore _store = new();

  [Fact]
  public void NextTurn_PrimeiraChamada_AbreConversaNova()
  {
    var conversation = _store.NextTurn("exec-1", "claude");

    Assert.True(conversation.IsNew);
    Assert.NotEqual(Guid.Empty, conversation.Id);
  }

  [Fact]
  public void NextTurn_ChamadasSeguintes_RetomamAMesmaConversa()
  {
    var first = _store.NextTurn("exec-1", "claude");
    var second = _store.NextTurn("exec-1", "claude");
    var third = _store.NextTurn("exec-1", "claude");

    Assert.Equal(first.Id, second.Id);
    Assert.Equal(first.Id, third.Id);
    Assert.False(second.IsNew);
    Assert.False(third.IsNew);
  }

  /// <summary>Execucoes diferentes nao podem se cruzar: e o que a tag por execucao garante
  /// (ver ChatClientRouter.ResolveSessionTag).</summary>
  [Fact]
  public void NextTurn_ExecucoesDiferentes_NaoCompartilhamConversa()
  {
    var first = _store.NextTurn("exec-1", "claude");
    var other = _store.NextTurn("exec-2", "claude");

    Assert.NotEqual(first.Id, other.Id);
    Assert.True(other.IsNew);
  }

  /// <summary>Trocar de CLI no meio da execucao nao pode tentar retomar no claude uma sessao
  /// que existe no copilot.</summary>
  [Fact]
  public void NextTurn_FerramentasDiferentes_NaoCompartilhamConversa()
  {
    var claude = _store.NextTurn("exec-1", "claude");
    var copilot = _store.NextTurn("exec-1", "copilot");

    Assert.NotEqual(claude.Id, copilot.Id);
    Assert.True(copilot.IsNew);
  }

  [Fact]
  public void DeliveredParts_ConversaNova_VemVazio()
    => Assert.Empty(_store.DeliveredParts(Guid.NewGuid()));

  [Fact]
  public void RecordDelivered_AcumulaSemDuplicar()
  {
    var conversation = _store.NextTurn("exec-1", "claude");

    _store.RecordDelivered(conversation.Id, ["hash-a", "hash-b"]);
    _store.RecordDelivered(conversation.Id, ["hash-b", "hash-c"]);

    var parts = _store.DeliveredParts(conversation.Id);

    Assert.Equal(3, parts.Count);
    Assert.Contains("hash-a", parts);
    Assert.Contains("hash-c", parts);
  }

  [Fact]
  public void RecordDelivered_ListaVazia_NaoCriaEntrada()
  {
    var conversation = _store.NextTurn("exec-1", "claude");

    _store.RecordDelivered(conversation.Id, []);

    Assert.Empty(_store.DeliveredParts(conversation.Id));
  }

  [Fact]
  public void Forget_ProximoTurnoAbreConversaNovaESemHistorico()
  {
    var first = _store.NextTurn("exec-1", "claude");
    _store.RecordDelivered(first.Id, ["hash-a"]);

    _store.Forget("exec-1", "claude");
    var reopened = _store.NextTurn("exec-1", "claude");

    Assert.True(reopened.IsNew);
    Assert.NotEqual(first.Id, reopened.Id);
    Assert.Empty(_store.DeliveredParts(reopened.Id));
    Assert.Empty(_store.DeliveredParts(first.Id));
  }

  [Fact]
  public void Forget_ConversaInexistente_NaoQuebra()
  {
    _store.Forget("exec-desconhecida", "claude");

    Assert.True(_store.NextTurn("exec-desconhecida", "claude").IsNew);
  }

  [Theory]
  [InlineData("", "claude")]
  [InlineData("   ", "claude")]
  [InlineData("exec-1", "")]
  public void NextTurn_TagOuFerramentaVazia_Recusa(string sessionTag, string cliTool)
    => Assert.Throws<ArgumentException>(() => _store.NextTurn(sessionTag, cliTool));

  /// <summary>
  /// Steps paralelos da mesma execucao (fan-out) nao podem abrir duas conversas: quem chega
  /// junto tem de sair com o mesmo id, e exatamente UM enxerga a conversa como nova.
  /// </summary>
  [Fact]
  public void NextTurn_ChamadasConcorrentes_AbremUmaUnicaConversa()
  {
    var results = new CliConversation[64];

    Parallel.For(0, results.Length, i => results[i] = _store.NextTurn("exec-paralela", "claude"));

    Assert.Single(results.Select(r => r.Id).Distinct());
    Assert.Single(results.Where(r => r.IsNew));
  }

  /// <summary>
  /// Repete a disputa muitas vezes com largada sincronizada. O teste acima passava por
  /// sorte de escalonamento: com <c>GetOrAdd</c> a factory rodava em varias threads e
  /// mais de uma marcava <c>IsNew</c>, mas isso so aparecia quando o timing colaborava —
  /// falhava isolado e passava dentro da suite. Aqui a barreira força a colisao.
  /// </summary>
  [Fact]
  public void NextTurn_SobDisputaRepetida_ExatamenteUmVeConversaNova()
  {
    for (var rodada = 0; rodada < 200; rodada++)
    {
      var store = new CliConversationStore();
      var tag = $"exec-{rodada}";
      var largada = new ManualResetEventSlim(false);
      var results = new CliConversation[Environment.ProcessorCount * 4];

      var threads = Enumerable.Range(0, results.Length).Select(i => new Thread(() =>
      {
        largada.Wait();
        results[i] = store.NextTurn(tag, "claude");
      })).ToArray();

      foreach (var t in threads) t.Start();
      largada.Set();
      foreach (var t in threads) t.Join();

      Assert.Single(results.Select(r => r.Id).Distinct());
      Assert.Single(results.Where(r => r.IsNew));
    }
  }

  /// <summary>Esquecer e reabrir tem de produzir conversa nova: o id antigo nao pode
  /// sobreviver ao <c>Forget</c>, senao um retry tentaria retomar sessao inexistente.</summary>
  [Fact]
  public void NextTurn_AposForget_AbreConversaNovaComOutroId()
  {
    var primeira = _store.NextTurn("exec-reciclada", "claude");
    _store.Forget("exec-reciclada", "claude");
    var segunda = _store.NextTurn("exec-reciclada", "claude");

    Assert.True(primeira.IsNew);
    Assert.True(segunda.IsNew);
    Assert.NotEqual(primeira.Id, segunda.Id);
  }

  /// <summary>
  /// Tags distintas nao compartilham o que ja foi entregue. E o que torna seguro o escopo de
  /// sessao por etapa (RIC-257): se o historico de blocos fosse chaveado pela tag da execucao
  /// em vez da conversa, uma etapa com conversa nova receberia blocos marcados como "ja
  /// enviado nesta sessao" que aquela conversa nunca viu — o agente perderia informacao em
  /// silencio, sem erro e sem log.
  /// </summary>
  [Fact]
  public void DeliveredParts_ConversasDistintas_NaoCompartilhamHistorico()
  {
    var etapa1 = _store.NextTurn("exec-1:step-1", "claude");
    _store.RecordDelivered(etapa1.Id, new[] { "fingerprint-a", "fingerprint-b" });

    var etapa5 = _store.NextTurn("exec-1:step-5", "claude");

    Assert.NotEqual(etapa1.Id, etapa5.Id);
    Assert.True(etapa5.IsNew);
    Assert.Empty(_store.DeliveredParts(etapa5.Id));
    Assert.Equal(2, _store.DeliveredParts(etapa1.Id).Count);
  }
}

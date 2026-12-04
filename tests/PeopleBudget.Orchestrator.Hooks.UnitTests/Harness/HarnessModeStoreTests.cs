using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Harness;

/// <summary>
/// Resposta do harness gravada por sessao. O hook e o comando rodam em processos diferentes; o
/// que um grava o outro precisa ler pela mesma chave, senao a pessoa responde "Nao" e os hooks
/// de orquestracao continuam rodando.
/// </summary>
public sealed class HarnessModeStoreTests : IDisposable
{
  private readonly string _home = Path.Combine(Path.GetTempPath(), "harness-store-" + Guid.NewGuid().ToString("N"));

  public void Dispose()
  {
    if (Directory.Exists(_home)) Directory.Delete(_home, recursive: true);
  }

  [Fact]
  public void SessaoSemResposta_ESemDecisao()
  {
    Assert.Equal(EHarnessMode.Undecided, new HarnessModeStore(_home).Get("sessao-a"));
  }

  [Theory]
  [InlineData(EHarnessMode.On)]
  [InlineData(EHarnessMode.Off)]
  public void RespostaGravadaELidaPorOutraInstancia(EHarnessMode mode)
  {
    new HarnessModeStore(_home).Set("sessao-a", mode);

    Assert.Equal(mode, new HarnessModeStore(_home).Get("sessao-a"));
  }

  [Fact]
  public void RespostaDeUmaSessaoNaoVazaParaOutra()
  {
    var store = new HarnessModeStore(_home);
    store.Set("sessao-a", EHarnessMode.Off);

    Assert.Equal(EHarnessMode.Undecided, store.Get("sessao-b"));
  }

  [Fact]
  public void NovaRespostaSubstituiAAnterior()
  {
    var store = new HarnessModeStore(_home);
    store.Set("sessao-a", EHarnessMode.Off);
    store.Set("sessao-a", EHarnessMode.On);

    Assert.Equal(EHarnessMode.On, store.Get("sessao-a"));
  }

  [Fact]
  public void SemIdDeSessao_UsaAChaveDefault()
  {
    var store = new HarnessModeStore(_home);
    store.Set(null, EHarnessMode.Off);

    Assert.Equal(EHarnessMode.Off, store.Get(""));
    Assert.True(File.Exists(Path.Combine(_home, "harness", "default.json")));
  }

  [Fact]
  public void IdComCaminho_NaoEscapaDaPasta()
  {
    new HarnessModeStore(_home).Set("../../fora", EHarnessMode.Off);

    Assert.Single(Directory.EnumerateFiles(Path.Combine(_home, "harness")));
    Assert.False(File.Exists(Path.Combine(_home, "fora.json")));
  }

  [Fact]
  public void ArquivoCorrompido_ValeComoSemResposta()
  {
    var folder = Path.Combine(_home, "harness");
    Directory.CreateDirectory(folder);
    File.WriteAllText(Path.Combine(folder, "sessao-a.json"), "{ nao e json");

    Assert.Equal(EHarnessMode.Undecided, new HarnessModeStore(_home).Get("sessao-a"));
  }

  [Fact]
  public void RespostaComMaisDeSeteDias_ApagadaAoGravarOutra()
  {
    var store = new HarnessModeStore(_home);
    store.Set("antiga", EHarnessMode.Off);
    var old = Path.Combine(_home, "harness", "antiga.json");
    File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-8));

    store.Set("nova", EHarnessMode.On);

    Assert.False(File.Exists(old));
    Assert.Equal(EHarnessMode.On, store.Get("nova"));
  }

  [Fact]
  public void RespostaRecente_SobreviveALimpeza()
  {
    var store = new HarnessModeStore(_home);
    store.Set("recente", EHarnessMode.Off);
    File.SetLastWriteTimeUtc(Path.Combine(_home, "harness", "recente.json"), DateTime.UtcNow.AddDays(-6));

    store.Set("nova", EHarnessMode.On);

    Assert.Equal(EHarnessMode.Off, store.Get("recente"));
  }
}

/// <summary>Sessao lancada pelo Portal ou pelo Worker e sempre harness ligado.</summary>
public class HarnessModeResolverTests
{
  private readonly FakeHarnessModeStore _store = new();

  [Fact]
  public void SessaoInterativa_UsaARespostaGravada()
  {
    _store.Mode = EHarnessMode.Off;
    var resolver = new HarnessModeResolver(_store, _ => null);

    Assert.False(resolver.IsPortalLaunched);
    Assert.Equal(EHarnessMode.Off, resolver.Resolve("sessao-a"));
  }

  [Theory]
  [InlineData("PEOPLEBUDGET_ACTIVE_AGENT")]
  [InlineData("PEOPLEBUDGET_TOKEN")]
  public void SessaoDoPortalOuDoWorker_SempreLigado(string variable)
  {
    _store.Mode = EHarnessMode.Off;
    var resolver = new HarnessModeResolver(_store, name => name == variable ? "valor" : null);

    Assert.True(resolver.IsPortalLaunched);
    Assert.Equal(EHarnessMode.On, resolver.Resolve("sessao-a"));
  }

  [Fact]
  public void VariavelEmBranco_NaoContaComoPortal()
  {
    var resolver = new HarnessModeResolver(_store, _ => "   ");

    Assert.False(resolver.IsPortalLaunched);
  }

  internal sealed class FakeHarnessModeStore : Application.Abstractions.IHarnessModeStore
  {
    public EHarnessMode Mode { get; set; } = EHarnessMode.Undecided;

    public string? LastSession { get; private set; }

    public EHarnessMode Get(string? sessionId)
    {
      LastSession = sessionId;
      return Mode;
    }

    public void Set(string? sessionId, EHarnessMode mode)
    {
      LastSession = sessionId;
      Mode = mode;
    }
  }
}

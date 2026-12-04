using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Infrastructure.Execution;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Execution;

/// <summary>
/// RIC-233. O que precisa ficar provado: a decisao de encurtar o trabalho de um step so
/// acontece quando o refinamento EXISTE em disco E alguem o avaliou como bom o bastante — e
/// que qualquer duvida cai no caminho completo, que e o comportamento de hoje.
///
/// <para>Motivo: na execucao de 09/08/2026 o SystemsArchitect gastou 57 voltas e 5,18 milhoes
/// de tokens reescrevendo um refinamento que o proprio prompt informava estar publicado.</para>
/// </summary>
public class RefinementReadinessProbeTests : IDisposable
{
  [Fact]
  public void DocumentoUnico_ShouldSerReconhecidoSemSpecLegada()
  {
    Directory.CreateDirectory(_folder);
    File.WriteAllText(Path.Combine(_folder, "tecnico.md"), "# Tecnico - RIC-282");
    var readiness = Sut().Probe(_folder, Fields(("aderencia_refinamento", "90")));
    Assert.True(readiness.SddPresent);
    Assert.Equal(90, readiness.Adherence);
  }
  private readonly string _folder = Path.Combine(
    Path.GetTempPath(), "pb-probe-" + Guid.NewGuid().ToString("N"));

  private RefinementReadinessProbe Sut() => new(NullLogger<RefinementReadinessProbe>.Instance);

  private string WithSdd()
  {
    Directory.CreateDirectory(_folder);
    File.WriteAllText(Path.Combine(_folder, "spec.md"), "# Spec");
    return _folder;
  }

  private static IReadOnlyList<IReadOnlyDictionary<string, IReadOnlyList<string>>?> Fields(
    params (string Key, string Value)[] entries)
    => [entries.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)[e.Value])];

  [Fact]
  public void ComPacoteEAderenciaAlta_ShouldPermitirCaminhoCurto()
  {
    var readiness = Sut().Probe(WithSdd(), Fields(("aderencia_refinamento", "90")));

    Assert.True(readiness.SddPresent);
    Assert.Equal(90, readiness.Adherence);
    Assert.True(readiness.AllowsShortPath(90));
  }

  /// <summary>Aderencia baixa significa que o refinamento nao cobre a demanda — refazer e o
  /// trabalho certo, nao desperdicio.</summary>
  [Fact]
  public void ComPacoteEAderenciaBaixa_ShouldExigirCaminhoCompleto()
  {
    var readiness = Sut().Probe(WithSdd(), Fields(("aderencia_refinamento", "40")));

    Assert.True(readiness.SddPresent);
    Assert.False(readiness.AllowsShortPath(90));
  }

  /// <summary>Nota alta sem pacote em disco nao adianta: o agente nao tem o que ler.</summary>
  [Fact]
  public void SemPacoteEmDisco_ShouldExigirCaminhoCompleto()
  {
    Directory.CreateDirectory(_folder);

    var readiness = Sut().Probe(_folder, Fields(("aderencia_refinamento", "100")));

    Assert.False(readiness.SddPresent);
    Assert.False(readiness.AllowsShortPath(90));
  }

  /// <summary>Ninguem avaliou e diferente de avaliaram mal — mas as duas caem no caminho
  /// completo, porque encurtar sem medida seria adivinhar.</summary>
  [Fact]
  public void SemNenhumaNota_ShouldDeixarAderenciaNulaEExigirCaminhoCompleto()
  {
    var readiness = Sut().Probe(WithSdd(), Fields(("scope", "backend")));

    Assert.True(readiness.SddPresent);
    Assert.Null(readiness.Adherence);
    Assert.False(readiness.AllowsShortPath(90));
  }

  /// <summary>
  /// Na execucao de 09/08 o ProductOwner deu 90 e o SystemsArchitect deu 85. Vale a mais
  /// RECENTE: quem viu o refinamento por ultimo viu tambem o que foi levantado antes.
  /// </summary>
  [Fact]
  public void ComNotasDivergentes_ShouldUsarAMaisRecente()
  {
    var fields = new List<IReadOnlyDictionary<string, IReadOnlyList<string>>?>
    {
      new Dictionary<string, IReadOnlyList<string>> { ["aderencia_refinamento"] = ["85"] },
      new Dictionary<string, IReadOnlyList<string>> { ["aderencia_refinamento"] = ["90"] }
    };

    var readiness = Sut().Probe(WithSdd(), fields);

    Assert.Equal(85, readiness.Adherence);
    Assert.False(readiness.AllowsShortPath(90));
  }

  [Theory]
  [InlineData("90", 90)]
  [InlineData(" 90 ", 90)]
  [InlineData("90%", 90)]
  public void NotaEscritaDeVariasFormas_ShouldSerLida(string raw, int expected)
    => Assert.Equal(expected, Sut().Probe(WithSdd(), Fields(("aderencia_refinamento", raw))).Adherence);

  /// <summary>Nota impossivel e ruido. Trata-la como medida seria pior que nao ter medida:
  /// sem nota, o step apenas faz o caminho completo.</summary>
  [Theory]
  [InlineData("muito alta")]
  [InlineData("-5")]
  [InlineData("150")]
  [InlineData("")]
  public void NotaInvalida_ShouldSerDescartada(string raw)
    => Assert.Null(Sut().Probe(WithSdd(), Fields(("aderencia_refinamento", raw))).Adherence);

  /// <summary>Sem workspace resolvido nao ha onde procurar — e a sonda nao pode lancar,
  /// porque falhar a sondagem nao pode impedir o step de rodar.</summary>
  [Fact]
  public void SemCaminhoDeEntregas_ShouldDevolverNoneSemLancar()
  {
    var readiness = Sut().Probe(null, Fields(("aderencia_refinamento", "90")));

    Assert.False(readiness.SddPresent);
    Assert.False(readiness.AllowsShortPath(90));
  }

  public void Dispose()
  {
    if (Directory.Exists(_folder))
      Directory.Delete(_folder, recursive: true);
  }
}

using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Tools;

/// <summary>
/// A heuristica de indice faltando (RIC-229, Fase C).
///
/// O que ela protege: a recomendacao de indice precisa vir do PLANO, nao do nome do
/// campo. Sem isso a resposta soa tecnica, nao tem evidencia, e o usuario nao consegue
/// distinguir uma da outra.
/// </summary>
public class ProductDatabaseExplainResultTests
{
  private static ProductDatabaseExplainResult Plan(
    string stage,
    long examined,
    long returned,
    string? indexName = null)
    => new(
      "Employee", stage, indexName, examined, returned, 120, "{}",
      new ProductDatabaseQuery("tenant", "explain", "Employee"));

  /// <summary>O caso classico: varreu a colecao inteira para devolver quase nada.</summary>
  [Fact]
  public void Collscan_ExaminandoMuitoParaDevolverPouco_ShouldSugerirIndice()
    => Assert.True(Plan("COLLSCAN", examined: 818_000, returned: 12).SuggestsMissingIndex);

  /// <summary>Com indice em uso nao ha o que recomendar, por pior que seja o volume.</summary>
  [Fact]
  public void Ixscan_ShouldNaoSugerirIndice()
    => Assert.False(Plan("IXSCAN", examined: 818_000, returned: 12, indexName: "Active_1").SuggestsMissingIndex);

  /// <summary>Varredura numa colecao pequena nao justifica indice: o custo de escrita
  /// nao se paga.</summary>
  [Fact]
  public void Collscan_EmColecaoPequena_ShouldNaoSugerirIndice()
    => Assert.False(Plan("COLLSCAN", examined: 55, returned: 9).SuggestsMissingIndex);

  /// <summary>Varreu muito mas o filtro aproveitou quase tudo — o indice nao mudaria
  /// nada, porque a consulta realmente precisa daqueles documentos.</summary>
  [Fact]
  public void Collscan_ComFiltroPoucoSeletivo_ShouldNaoSugerirIndice()
    => Assert.False(Plan("COLLSCAN", examined: 10_000, returned: 9_500).SuggestsMissingIndex);

  [Fact]
  public void Collscan_NaFronteiraDaSeletividade_ShouldSugerirIndice()
    => Assert.True(Plan("COLLSCAN", examined: 20_000, returned: 100).SuggestsMissingIndex);

  [Theory]
  [InlineData("collscan")]
  [InlineData("COLLSCAN")]
  public void Estagio_ShouldSerComparadoSemCaixa(string stage)
    => Assert.True(Plan(stage, examined: 818_000, returned: 12).SuggestsMissingIndex);
}

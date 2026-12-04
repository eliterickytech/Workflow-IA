using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Tools;

/// <summary>
/// A allowlist de estagios (RIC-229).
///
/// Agregacao e o unico caminho de LEITURA capaz de escrever: `$out` sobrescreve uma
/// colecao inteira e `$merge` grava noutra, os dois no meio de um pipeline que o resto
/// do sistema trata como consulta. Estes testes existem para essa porta nao abrir.
/// </summary>
public class AggregationStageGuardTests
{
  [Theory]
  [InlineData("""[{"$match":{"Active":true}}]""")]
  [InlineData("""[{"$match":{"Active":true}},{"$group":{"_id":"$EmployerId","total":{"$sum":1}}}]""")]
  [InlineData("""[{"$lookup":{"from":"Employer","localField":"EmployerId","foreignField":"_id","as":"e"}}]""")]
  [InlineData("""[{"$match":{}},{"$unwind":"$itens"},{"$sort":{"Nome":1}}]""")]
  public void Inspect_PipelineDeLeitura_ShouldAceitar(string pipeline)
    => Assert.True(AggregationStageGuard.Inspect(pipeline).Allowed);

  /// <summary>Nenhum destes tem "write" no nome, e todos gravam ou executam codigo.</summary>
  [Theory]
  [InlineData("""[{"$match":{}},{"$out":"OutraColecao"}]""")]
  [InlineData("""[{"$merge":{"into":"OutraColecao"}}]""")]
  [InlineData("""[{"$function":{"body":"function(){}"}}]""")]
  [InlineData("""[{"$accumulator":{"init":"function(){}"}}]""")]
  public void Inspect_EstagioQueEscreveOuExecutaCodigo_ShouldRecusar(string pipeline)
  {
    var verdict = AggregationStageGuard.Inspect(pipeline);

    Assert.False(verdict.Allowed);
    Assert.Contains("leitura", verdict.RejectionReason);
  }

  [Fact]
  public void Inspect_EstagioDesconhecido_ShouldRecusarPorPadrao()
  {
    var verdict = AggregationStageGuard.Inspect("""[{"$estagioInventado":{}}]""");

    Assert.False(verdict.Allowed);
    Assert.Contains("$estagioInventado", verdict.RejectionReason);
  }

  /// <summary>Um $lookup sem teto sobre BudgetAllocation (818 mil documentos) derruba a
  /// resposta e o contexto do modelo junto.</summary>
  [Fact]
  public void Inspect_PipelineSemLimit_ShouldAcrescentarOTeto()
  {
    var stages = AggregationStageGuard.Inspect("""[{"$match":{"Active":true}}]""").Stages!;

    Assert.Equal(2, stages.Count);
    Assert.Equal("$limit", stages[^1].GetElement(0).Name);
    Assert.Equal(AggregationStageGuard.MaximumLimit, stages[^1]["$limit"].AsInt32);
  }

  [Fact]
  public void Inspect_PipelineComLimitProprio_ShouldPreservar()
  {
    var stages = AggregationStageGuard.Inspect("""[{"$match":{}},{"$limit":5}]""").Stages!;

    Assert.Equal(2, stages.Count);
    Assert.Equal(5, stages[^1]["$limit"].AsInt32);
  }

  [Fact]
  public void Inspect_LimitAcimaDoTeto_ShouldSerReduzido()
  {
    var stages = AggregationStageGuard.Inspect("""[{"$match":{}}]""", limit: 5000).Stages!;

    Assert.Equal(AggregationStageGuard.MaximumLimit, stages[^1]["$limit"].AsInt32);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("[]")]
  public void Inspect_PipelineVazio_ShouldRecusar(string? pipeline)
    => Assert.False(AggregationStageGuard.Inspect(pipeline).Allowed);

  [Fact]
  public void Inspect_JsonInvalido_ShouldRecusarSemExplodir()
  {
    var verdict = AggregationStageGuard.Inspect("[{$match:");

    Assert.False(verdict.Allowed);
    Assert.Contains("JSON", verdict.RejectionReason);
  }

  [Fact]
  public void Inspect_EstagioQueNaoEObjeto_ShouldRecusar()
    => Assert.False(AggregationStageGuard.Inspect("""["$match"]""").Allowed);
}

using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Tools;

/// <summary>
/// A guarda de operacao do modo `Base de dados` (RIC-229). O que esta coberto aqui nao
/// e "a string bate": e que a recusa acontece por allowlist, alcanca os disfarces de
/// escrita e oferece o caminho certo quando ele existe.
/// </summary>
public class QueryOperationGuardTests
{
  [Theory]
  [InlineData("find", EQueryOperation.Find)]
  [InlineData("count", EQueryOperation.Count)]
  [InlineData("countDocuments", EQueryOperation.Count)]
  [InlineData("aggregate", EQueryOperation.Aggregate)]
  [InlineData("insert", EQueryOperation.Insert)]
  [InlineData("insertMany", EQueryOperation.Insert)]
  [InlineData("update", EQueryOperation.Update)]
  [InlineData("updateMany", EQueryOperation.Update)]
  public void Classify_OperacaoPermitida_ShouldAceitar(string input, EQueryOperation expected)
  {
    var verdict = QueryOperationGuard.Classify(input);

    Assert.True(verdict.Allowed);
    Assert.Equal(expected, verdict.Operation);
  }

  [Fact]
  public void Classify_CaixaDiferente_ShouldAceitar()
    => Assert.True(QueryOperationGuard.Classify("UPDATEMANY").Allowed);

  [Theory]
  [InlineData("delete")]
  [InlineData("deleteOne")]
  [InlineData("deleteMany")]
  [InlineData("remove")]
  public void Classify_Exclusao_ShouldRecusar(string input)
    => Assert.False(QueryOperationGuard.Classify(input).Allowed);

  /// <summary>
  /// Recusar exclusao sem dizer o que fazer empurraria o usuario para escrever o
  /// deleteMany na mao no Studio 3T — pior do que se o modulo tivesse gerado.
  /// </summary>
  [Fact]
  public void Classify_Exclusao_ShouldOferecerSoftDelete()
  {
    var verdict = QueryOperationGuard.Classify("deleteMany");

    Assert.NotNull(verdict.Alternative);
    Assert.Contains("Active", verdict.Alternative);
  }

  /// <summary>
  /// Os disfarces: nenhum tem "delete" no nome e todos gravam ou destroem. Sao o
  /// motivo de a guarda ser allowlist.
  /// </summary>
  [Theory]
  [InlineData("drop")]
  [InlineData("dropDatabase")]
  [InlineData("renameCollection")]
  [InlineData("$out")]
  [InlineData("$merge")]
  [InlineData("findAndModify")]
  [InlineData("bulkWrite")]
  public void Classify_EscritaDisfarcada_ShouldRecusar(string input)
  {
    var verdict = QueryOperationGuard.Classify(input);

    Assert.False(verdict.Allowed);
    Assert.False(string.IsNullOrWhiteSpace(verdict.RejectionReason));
  }

  [Fact]
  public void Classify_OperacaoDesconhecida_ShouldRecusarPorPadrao()
  {
    var verdict = QueryOperationGuard.Classify("mapReduce");

    Assert.False(verdict.Allowed);
    Assert.Contains("mapReduce", verdict.RejectionReason);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Classify_OperacaoVazia_ShouldRecusar(string? input)
    => Assert.False(QueryOperationGuard.Classify(input).Allowed);

  /// <summary>Decide COMO validar: leitura roda a query real com teto; escrita roda
  /// apenas o seletor, sem aplicar nada.</summary>
  [Theory]
  [InlineData(EQueryOperation.Insert, true)]
  [InlineData(EQueryOperation.Update, true)]
  [InlineData(EQueryOperation.Find, false)]
  [InlineData(EQueryOperation.Count, false)]
  [InlineData(EQueryOperation.Aggregate, false)]
  public void IsWrite_ShouldSepararLeituraDeEscrita(EQueryOperation operation, bool expected)
    => Assert.Equal(expected, QueryOperationGuard.IsWrite(operation));

  [Fact]
  public void AllowedNames_ShouldExporAsCincoOperacoes()
    => Assert.Equal(
      ["find", "count", "aggregate", "insert", "update"],
      QueryOperationGuard.AllowedNames());
}

using MongoDB.Bson;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Tools;

/// <summary>Resumo do explain executionStats usado pelo product_db_explain e pelas capturas da revisao.</summary>
public class ExplainWorkSummaryTests
{
  [Fact]
  public void Find_FetchSobreIxscan_DevolveIxscanEIndice()
  {
    var work = ExplainWorkSummary.Summarize("""
      {"executionStats":{"nReturned":20,"totalDocsExamined":20,"totalKeysExamined":25,
        "executionStages":{"stage":"LIMIT","inputStage":{"stage":"FETCH","inputStage":{"stage":"IXSCAN","indexName":"Active_1"}}}}}
      """);

    Assert.Equal(new(20, 25, 20, "IXSCAN", "Active_1"), work);
  }

  [Fact]
  public void Or_ComUmRamoEmCollscan_PriorizaCollscan()
  {
    var work = ExplainWorkSummary.Summarize("""
      {"executionStats":{"nReturned":5,"totalDocsExamined":900,"totalKeysExamined":3,
        "executionStages":{"stage":"SUBPLAN","inputStage":{"stage":"OR","inputStages":[
          {"stage":"IXSCAN","indexName":"a_1"},{"stage":"COLLSCAN"}]}}}}
      """);

    Assert.Equal("COLLSCAN", work.Stage);
    Assert.Equal("a_1", work.IndexName);
    Assert.Equal(900, work.DocsExamined);
  }

  [Fact]
  public void AggregateClassico_LeOCursorDoPrimeiroEstagio()
  {
    var work = ExplainWorkSummary.Summarize("""
      {"stages":[{"$cursor":{"queryPlanner":{},"executionStats":{"nReturned":3,"totalDocsExamined":3000,"totalKeysExamined":0,
        "executionStages":{"stage":"COLLSCAN"}}}},{"$group":{}}]}
      """);

    Assert.Equal(new(3000, 0, 3, "COLLSCAN", null), work);
  }

  [Fact]
  public void ArvoreSbe_SemNomeClassico_UsaOWinningPlan()
  {
    var work = ExplainWorkSummary.Summarize("""
      {"queryPlanner":{"winningPlan":{"queryPlan":{"stage":"FETCH","inputStage":{"stage":"IXSCAN","indexName":"ix"}}}},
       "executionStats":{"nReturned":1,"totalDocsExamined":1,"totalKeysExamined":1,"executionStages":{"stage":"nlj","innerStage":{"stage":"seek"}}}}
      """);

    Assert.Equal("IXSCAN", work.Stage);
    Assert.Equal("ix", work.IndexName);
  }

  [Fact]
  public void SemExecutionStats_ZerosEDesconhecido()
    => Assert.Equal(new(0, 0, 0, "DESCONHECIDO", null), ExplainWorkSummary.Summarize(new BsonDocument()));
}

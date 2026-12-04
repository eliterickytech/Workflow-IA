using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

/// <summary>
/// O checklist da execucao guarda os itens num campo privado: sem o class map, a lista sairia vazia do
/// banco e o checklist voltaria a ter so os fixos, sem sintoma ate a conclusao ser recusada.
/// </summary>
public class ExecutionChecklistSerializationTests
{
  public ExecutionChecklistSerializationTests() => MongoClassMapRegistration.Register();

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void StageOutcomeSurvivesBsonRoundTrip(bool succeeded)
  {
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-1", ["Filtro"], DateTime.UtcNow);
    checklist.CheckStage(4, Guid.NewGuid(), "ExpertDeveloper", "branch", "Resultado da branch conferido", false, DateTime.UtcNow, succeeded);
    var back = BsonSerializer.Deserialize<ExecutionChecklist>(checklist.ToBsonDocument());
    Assert.Equal(succeeded, Assert.Single(back.StageEvidence).Succeeded);
  }

  [Fact]
  public void LegacyStageEvidenceWithoutOutcomeKeepsItsSuccessfulMeaning()
  {
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-1", ["Filtro"], DateTime.UtcNow);
    checklist.CheckStage(4, Guid.NewGuid(), "ExpertDeveloper", "branch", "Branch conferida antes da atualizacao", false, DateTime.UtcNow);
    var bson = checklist.ToBsonDocument();
    bson["stageEvidence"].AsBsonArray[0].AsBsonDocument.Remove("succeeded");
    var back = BsonSerializer.Deserialize<ExecutionChecklist>(bson);
    Assert.True(Assert.Single(back.StageEvidence).Succeeded);
  }

  [Fact]
  public void RoundTripPreservaItensMarcacaoEVersao()
  {
    var now = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-1", ["Filtro visivel"], now);
    checklist.Check("ac-1", "teste verde", "agent", now);
    var runId = Guid.NewGuid();
    checklist.EnableStagePolicy();
    checklist.CheckStage(4, runId, "ExpertDeveloper", "branch", "Branch e base conferidas", false, now);
    checklist.MarkSystem(EChecklistItemKind.PullRequest, "PR 101", now);

    var bson = checklist.ToBsonDocument();
    var back = BsonSerializer.Deserialize<ExecutionChecklist>(bson);

    Assert.True(bson.Contains("items"));
    Assert.False(bson.Contains("pending"));
    Assert.Equal(checklist.Id, back.Id);
    Assert.Equal(checklist.Version, back.Version);
    Assert.Equal(1, back.StagePolicyVersion);
    var proof = Assert.Single(back.StageEvidence);
    Assert.Equal(runId, proof.StepRunId);
    Assert.Equal("Branch e base conferidas", proof.Evidence);
    Assert.Equal(EChecklistCriteriaSource.Issue, back.CriteriaSource);
    Assert.Equal(checklist.Items.Select(i => (i.Id, i.Checked, i.Evidence, i.IsFixed)),
      back.Items.Select(i => (i.Id, i.Checked, i.Evidence, i.IsFixed)));
  }
}

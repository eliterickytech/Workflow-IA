using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CodeReview;

[Collection("mongo")]
public class CodeReviewerMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("code_review_" + Guid.NewGuid().ToString("N"));
  private static BsonDocument Reviewer() => SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Single(a => a["name"] == "CodeReviewer").DeepClone().AsBsonDocument;
  private Task Run() => new M056_FullstackCodeReviewer().UpAsync(new MongoMigrationContext(_database, new ConfigurationBuilder().Build()));
  private Task Centralize() => new M057_CodeReviewerDatabaseTemplate().UpAsync(new MongoMigrationContext(_database, new ConfigurationBuilder().Build()));
  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);

  [Fact]
  public async Task DatabaseTemplateMigrationPreservesPortalEditsAndRemovesEmbeddedCopyIdempotently()
  {
    var agents = _database.GetCollection<BsonDocument>("agents");
    await agents.InsertOneAsync(Reviewer());
    await Run();
    var before = await agents.Find(new BsonDocument("name", "CodeReviewer")).SingleAsync();
    var templates = _database.GetCollection<BsonDocument>("prompt_templates");
    var filter = new BsonDocument("name", M056_FullstackCodeReviewer.ReportTemplateName);
    await templates.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set("content", "Editado no Portal").Set("version", "v42"));
    var edited = await templates.Find(filter).SingleAsync();

    await Centralize();
    var first = await agents.Find(new BsonDocument("name", "CodeReviewer")).SingleAsync();
    await Centralize();
    Assert.Equal(first, await agents.Find(new BsonDocument("name", "CodeReviewer")).SingleAsync());
    Assert.Equal(edited, await templates.Find(filter).SingleAsync());
    Assert.Equal(before["tools"], first["tools"]);
    Assert.Equal(before["llm_provider_modelId"], first["llm_provider_modelId"]);
    var instructions = first["instructions"].AsBsonArray.OfType<BsonDocument>().ToList();
    Assert.DoesNotContain(instructions, i => i["category"] == "output-format:code-reviewer.review-report");
    Assert.Equal(M056_FullstackCodeReviewer.ReportTemplateName,
      Assert.Single(instructions.Where(i => i["category"] == M057_CodeReviewerDatabaseTemplate.ReferenceCategory))["content"].AsString);
    Assert.DoesNotContain(instructions, i => i["content"].AsString.Contains("## Identificacao", StringComparison.Ordinal));
  }

  [Fact]
  public async Task MigrationPreservesBindingsAndOtherAgentsAndDoesNotDuplicateItsContract()
  {
    var reviewer = Reviewer();
    var unrelated = Reviewer();
    unrelated["_id"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    unrelated["name"] = "ExpertDeveloper";
    var agents = _database.GetCollection<BsonDocument>("agents");
    await agents.InsertManyAsync([reviewer, unrelated]);
    var skillSeed = SeedResources.ReadArray("skills.json").OfType<BsonDocument>().Single(s => s["name"] == "code-review-quality-gate");
    await _database.GetCollection<BsonDocument>("skills").InsertOneAsync(skillSeed);
    await Run();
    var first = await agents.Find(new BsonDocument("name", "CodeReviewer")).SingleAsync();
    await Run();
    var second = await agents.Find(new BsonDocument("name", "CodeReviewer")).SingleAsync();
    Assert.Equal(first, second);
    Assert.Equal(reviewer["_id"], second["_id"]);
    Assert.Equal(reviewer["llm_providerId"], second["llm_providerId"]);
    Assert.Equal(reviewer["llm_provider_modelId"], second["llm_provider_modelId"]);
    Assert.Equal(reviewer["promptFormId"], second["promptFormId"]);
    Assert.Equal(reviewer["tools"], second["tools"]);
    Assert.Equal(unrelated, await agents.Find(new BsonDocument("name", "ExpertDeveloper")).SingleAsync());
    var typed = await _database.GetCollection<Agent>("agents").Find(a => a.Name == "CodeReviewer").SingleAsync();
    Assert.Equal("Revisor de Codigo", typed.DisplayName);
    Assert.Null(typed.SubProjectScope);
    Assert.Equal("code-review.md", Assert.Single(typed.Outputs).Name);
    Assert.Single(typed.Skills);
    Assert.Contains("frontend e backend", typed.SectionData["titulo"]);
    Assert.Contains("diff integral", typed.SectionData["tarefa"]);
    Assert.Contains("comentarios inline", typed.SectionData["tarefa"]);
  }

  [Fact]
  public async Task TemplateAndQualitySkillAreReadableAndKeepUncheckedEvidenceBasedItems()
  {
    await _database.GetCollection<BsonDocument>("agents").InsertOneAsync(Reviewer());
    await Run();
    var template = await _database.GetCollection<BsonDocument>("prompt_templates")
      .Find(new BsonDocument("name", M056_FullstackCodeReviewer.ReportTemplateName)).SingleAsync();
    var content = template["content"].AsString;
    Assert.Contains("data/{slug}/out/{ISSUE}/code-review.md", content);
    Assert.Contains("- [ ] {CA-ID}", content);
    Assert.Contains("SHA origem", content);
    Assert.Contains("Codigo frontend", content);
    Assert.Contains("Codigo backend", content);
    Assert.Contains("sem extras injustificados", content);
    Assert.Contains("Nao ficaram comentarios inline", content);
    Assert.DoesNotContain("\n- [x]", content);
    var version = template["version"];
    await Run();
    Assert.Equal(version, (await _database.GetCollection<BsonDocument>("prompt_templates")
      .Find(new BsonDocument("name", M056_FullstackCodeReviewer.ReportTemplateName)).SingleAsync())["version"]);
    var skill = await _database.GetCollection<Skill>("skills").Find(s => s.Name == "code-review-quality-gate").SingleAsync();
    Assert.True(skill.IsActive);
    Assert.Contains("SonarQube e opcional", skill.Content);
    Assert.Contains("indisponibilidade nao impedem aprovacao", skill.Content);
    Assert.DoesNotContain("Sonar indisponivel, sem credencial", skill.Content);
    Assert.Contains("nao aprove", skill.Content);
    Assert.Contains("strings, URLs, regex", skill.Content);
  }

  [Fact]
  public async Task ExistingWorkflowStepsUseTheSameReportWithoutChangingOtherSteps()
  {
    var reviewer = Reviewer();
    await _database.GetCollection<BsonDocument>("agents").InsertOneAsync(reviewer);
    var otherStep = new BsonDocument { { "agentName", "ExpertDeveloper" }, { "outputArtifactPath", "implementation.md" } };
    var workflow = new BsonDocument { { "_id", "workflow-test" }, { "name", "Review" }, { "steps", new BsonArray
    {
      new BsonDocument { { "agentId", reviewer["_id"] }, { "outputArtifactPath", "old-report.md" } },
      otherStep
    } } };
    var workflows = _database.GetCollection<BsonDocument>("workflows");
    await workflows.InsertOneAsync(workflow);
    await Run();
    var saved = await workflows.Find(new BsonDocument("_id", "workflow-test")).SingleAsync();
    Assert.Equal("code-review.md", saved["steps"][0]["outputArtifactPath"].AsString);
    Assert.Equal(otherStep, saved["steps"][1]);
  }
}

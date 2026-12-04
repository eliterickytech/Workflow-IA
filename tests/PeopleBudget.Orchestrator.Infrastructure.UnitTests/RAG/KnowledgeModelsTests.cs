
namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// Cobertura dos documentos/modelos (POCOs) do modulo Knowledge: valida o
// round-trip get/set de cada propriedade, incluindo os defaults das colecoes.
public class KnowledgeModelsTests
{
  [Fact]
  public void ExecutionMemoryDocument_RoundTripsAllProperties()
  {
    var id = Guid.NewGuid();
    var execId = Guid.NewGuid();
    var wfId = Guid.NewGuid();
    var created = DateTime.UtcNow;
    var fresh = created.AddDays(45);
    var embedding = new[] { 0.1f, 0.2f };

    var doc = new ExecutionMemoryDocument
    {
      Id = id,
      Title = "t",
      Content = "c",
      ProjectScope = new List<string> { "p1" },
      ModuleScope = new List<string> { "m1" },
      Confidence = 0.7,
      CreatedAt = created,
      FreshUntil = fresh,
      HumanApproved = true,
      Metadata = new Dictionary<string, string> { ["k"] = "v" },
      Embedding = embedding,
      ExecutionId = execId,
      WorkflowId = wfId,
      Activity = "act",
      Status = "Completed",
      Agents = new List<string> { "dev" },
      ChangedFiles = new List<string> { "a.cs" },
      BuildSucceeded = true,
      TestsSucceeded = false,
      ApprovalFeedback = "ok",
      FailureReason = "none"
    };

    Assert.Equal(id, doc.Id);
    Assert.Equal("t", doc.Title);
    Assert.Equal("c", doc.Content);
    Assert.Equal("p1", Assert.Single(doc.ProjectScope));
    Assert.Equal("m1", Assert.Single(doc.ModuleScope));
    Assert.Equal(0.7, doc.Confidence);
    Assert.Equal(created, doc.CreatedAt);
    Assert.Equal(fresh, doc.FreshUntil);
    Assert.True(doc.HumanApproved);
    Assert.Equal("v", doc.Metadata["k"]);
    Assert.Same(embedding, doc.Embedding);
    Assert.Equal(execId, doc.ExecutionId);
    Assert.Equal(wfId, doc.WorkflowId);
    Assert.Equal("act", doc.Activity);
    Assert.Equal("Completed", doc.Status);
    Assert.Equal("dev", Assert.Single(doc.Agents));
    Assert.Equal("a.cs", Assert.Single(doc.ChangedFiles));
    Assert.True(doc.BuildSucceeded);
    Assert.False(doc.TestsSucceeded);
    Assert.Equal("ok", doc.ApprovalFeedback);
    Assert.Equal("none", doc.FailureReason);
  }

  [Fact]
  public void KnowledgeMemoryDocumentBase_HasEmptyCollectionDefaults()
  {
    // Usa a subclasse mais simples para exercitar os defaults do base.
    var doc = new ExecutionMemoryDocument();

    Assert.NotNull(doc.ProjectScope);
    Assert.Empty(doc.ProjectScope);
    Assert.NotNull(doc.ModuleScope);
    Assert.Empty(doc.ModuleScope);
    Assert.NotNull(doc.Metadata);
    Assert.Empty(doc.Metadata);
    Assert.NotNull(doc.Embedding);
    Assert.Empty(doc.Embedding);
  }
}

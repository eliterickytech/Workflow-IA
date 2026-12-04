using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using MemoryAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Memory.Memory;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Memory;

// RIC-80: aggregate Memory (memoria do operador sincronizada de data/memory/<name>.md).
public class MemoryTests
{
  [Fact]
  public void Create_SetsFields_AndDefaultsNodeType()
  {
    var sut = MemoryAggregate.Create("catalog-sync-ric63", "conteudo md", EMemoryType.Project, "resumo");

    Assert.Equal("catalog-sync-ric63", sut.Name);
    Assert.Equal("conteudo md", sut.Content);
    Assert.Equal(EMemoryType.Project, sut.Type);
    Assert.Equal("resumo", sut.Description);
    Assert.Equal("memory", sut.NodeType);
    Assert.Null(sut.OriginSessionId);
    Assert.Null(sut.Provenance);
    Assert.NotEqual(default, sut.CreatedAt);
    Assert.Equal(sut.CreatedAt, sut.UpdatedAt);
  }

  [Fact]
  public void Create_KeepsExplicitNodeTypeAndSession()
  {
    var sut = MemoryAggregate.Create("m", "c", EMemoryType.Feedback, "d", "custom-node", "sess-1");

    Assert.Equal("custom-node", sut.NodeType);
    Assert.Equal("sess-1", sut.OriginSessionId);
  }

  [Fact]
  public void ApplySyncedContent_UpdatesContentAndMetadata_PreservesCreatedAt()
  {
    var sut = MemoryAggregate.Create("m", "v1", EMemoryType.Project, "d1");
    var created = sut.CreatedAt;

    sut.ApplySyncedContent("v2", EMemoryType.User, "d2", "node", "sess");

    Assert.Equal("v2", sut.Content);
    Assert.Equal(EMemoryType.User, sut.Type);
    Assert.Equal("d2", sut.Description);
    Assert.Equal("node", sut.NodeType);
    Assert.Equal("sess", sut.OriginSessionId);
    Assert.Equal(created, sut.CreatedAt);
    Assert.True(sut.UpdatedAt >= created);
  }

  [Fact]
  public void ApplySyncedContent_BlankNodeType_FallsBackToMemory()
  {
    var sut = MemoryAggregate.Create("m", "v1", EMemoryType.Project);

    sut.ApplySyncedContent("v2", EMemoryType.Project, null, "   ", null);

    Assert.Equal("memory", sut.NodeType);
  }

  [Fact]
  public void SetProvenance_StoresProvenance_WithoutBumpingUpdatedAt()
  {
    var sut = MemoryAggregate.Create("m", "v", EMemoryType.Project);
    var updatedAt = sut.UpdatedAt;
    var provenance = new CatalogProvenance("data/memory/m.md", "abc", DateTime.UtcNow, ECatalogOrigin.File);

    sut.SetProvenance(provenance);

    Assert.Equal(provenance, sut.Provenance);
    Assert.Equal(updatedAt, sut.UpdatedAt);
  }
}

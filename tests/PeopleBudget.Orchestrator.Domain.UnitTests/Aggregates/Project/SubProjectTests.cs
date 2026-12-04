using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

public class SubProjectTests
{
  [Fact]
  public void Create_WithDisplayName_TrimsAndSetsDefaults()
  {
    var tech = TechnologyId.CreateNew();
    var by = Guid.NewGuid();

    var sut = SubProject.Create("Backend", "  BackEnd  ", "api", tech, "repo", by);

    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.Equal("Backend", sut.Name);
    Assert.Equal("BackEnd", sut.DisplayName); // trim aplicado
    Assert.Equal("api", sut.Description);
    Assert.Equal(tech, sut.TechnologyId);
    Assert.Equal("repo", sut.RepoPath);
    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.CreatedBy);
    Assert.NotEqual(default(DateTime), sut.CreatedAt);
    Assert.Null(sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
    Assert.Null(sut.ProjectId); // transiente, ainda nao anexado
    Assert.Empty(sut.Instructions);
    Assert.Empty(sut.Diagrams);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_WithBlankDisplayName_FallsBackToName(string? displayName)
  {
    var sut = SubProject.Create("Backend", displayName, "api", null, null, Guid.NewGuid());

    Assert.Equal("Backend", sut.DisplayName);
    Assert.Null(sut.TechnologyId);
    Assert.Null(sut.RepoPath);
  }

  [Fact]
  public void AttachProject_SetsTransientParentId()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    var projectId = ProjectId.CreateNew();

    sut.AttachProject(projectId);

    Assert.Equal(projectId, sut.ProjectId);
  }

  [Fact]
  public void AddInstruction_AppendsChildAndStampsUpdatedAt()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    sut.AddInstruction("coding", "Regra", "conteudo", 3);

    Assert.Single(sut.Instructions);
    var ins = sut.Instructions.First();
    Assert.Equal("coding", ins.Category);
    Assert.Equal("Regra", ins.Title);
    Assert.Equal("conteudo", ins.Content);
    Assert.Equal(3, ins.Order);
    Assert.Equal(sut.Id, ins.SubProjectId);
    Assert.NotEqual(Guid.Empty, ins.Id.Value);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void AddDiagram_AppendsChildAndStampsUpdatedAt()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    sut.AddDiagram("Fluxo", "graph TD; A-->B", "mermaid");

    Assert.Single(sut.Diagrams);
    var d = sut.Diagrams.First();
    Assert.Equal("Fluxo", d.Name);
    Assert.Equal("graph TD; A-->B", d.Content);
    Assert.Equal("mermaid", d.Format);
    Assert.Equal(sut.Id, d.SubProjectId);
    Assert.NotEqual(Guid.Empty, d.Id.Value);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Deactivate_SetsInactiveAndStampsUpdatedAt()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    sut.Deactivate();

    Assert.False(sut.IsActive);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Update_WithDisplayName_ReplacesFieldsAndTrims()
  {
    var sut = SubProject.Create("Backend", "BackEnd", "api", null, null, Guid.NewGuid());
    var tech = TechnologyId.CreateNew();
    var by = Guid.NewGuid();

    sut.Update("Backend2", "  BackEnd2  ", "api v2", tech, "new-repo", by);

    Assert.Equal("Backend2", sut.Name);
    Assert.Equal("BackEnd2", sut.DisplayName); // trim aplicado
    Assert.Equal("api v2", sut.Description);
    Assert.Equal(tech, sut.TechnologyId);
    Assert.Equal("new-repo", sut.RepoPath);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Update_WithBlankDisplayName_FallsBackToName(string? displayName)
  {
    var sut = SubProject.Create("Backend", "BackEnd", "api", TechnologyId.CreateNew(), "repo", Guid.NewGuid());

    sut.Update("Renamed", displayName, "d", null, null, Guid.NewGuid());

    Assert.Equal("Renamed", sut.DisplayName);
    Assert.Null(sut.TechnologyId);
    Assert.Null(sut.RepoPath);
  }

  [Fact]
  public void UpdateInstruction_WhenFound_ReplacesFieldsAndStampsUpdatedAt()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddInstruction("coding", "Regra", "conteudo", 1);
    var id = sut.Instructions.First().Id;

    sut.UpdateInstruction(id, "arquitetura", "Nova", "novo conteudo", 4);

    var ins = sut.Instructions.First();
    Assert.Equal("arquitetura", ins.Category);
    Assert.Equal("Nova", ins.Title);
    Assert.Equal("novo conteudo", ins.Content);
    Assert.Equal(4, ins.Order);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void UpdateInstruction_WhenMissing_ThrowsDomainException()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    Assert.Throws<DomainException>(
      () => sut.UpdateInstruction(SubProjectInstructionId.CreateNew(), "c", "t", "x", 0));
  }

  [Fact]
  public void RemoveInstruction_WhenFound_RemovesChildAndStampsUpdatedAt()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddInstruction("a", "t", "c", 1);
    var id = sut.Instructions.First().Id;

    sut.RemoveInstruction(id);

    Assert.Empty(sut.Instructions);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void RemoveInstruction_WhenMissing_ThrowsDomainException()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    Assert.Throws<DomainException>(
      () => sut.RemoveInstruction(SubProjectInstructionId.CreateNew()));
  }

  [Fact]
  public void ReorderInstructions_SetsOrderByPosition()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddInstruction("a", "t1", "c1", 10);
    sut.AddInstruction("b", "t2", "c2", 20);
    var first = sut.Instructions.First(i => i.Title == "t1").Id;
    var second = sut.Instructions.First(i => i.Title == "t2").Id;

    // Inverte a ordem: t2 passa a 0, t1 passa a 1.
    sut.ReorderInstructions(new[] { second, first });

    Assert.Equal(0, sut.Instructions.First(i => i.Title == "t2").Order);
    Assert.Equal(1, sut.Instructions.First(i => i.Title == "t1").Order);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void ReorderInstructions_WhenIdMissing_ThrowsDomainException()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddInstruction("a", "t1", "c1", 1);
    var existing = sut.Instructions.First().Id;

    Assert.Throws<DomainException>(
      () => sut.ReorderInstructions(new[] { existing, SubProjectInstructionId.CreateNew() }));
  }

  [Fact]
  public void UpdateDiagram_WhenFound_ReplacesFieldsAndStampsUpdatedAt()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddDiagram("Fluxo", "graph TD; A-->B", "mermaid");
    var id = sut.Diagrams.First().Id;

    sut.UpdateDiagram(id, "Arquitetura", "graph LR; X-->Y", "mermaid");

    var d = sut.Diagrams.First();
    Assert.Equal("Arquitetura", d.Name);
    Assert.Equal("graph LR; X-->Y", d.Content);
    Assert.Equal("mermaid", d.Format);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void UpdateDiagram_WhenMissing_ThrowsDomainException()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    Assert.Throws<DomainException>(
      () => sut.UpdateDiagram(SubProjectDiagramId.CreateNew(), "n", "c", "mermaid"));
  }

  [Fact]
  public void RemoveDiagram_WhenFound_RemovesChildAndStampsUpdatedAt()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddDiagram("Fluxo", "c", "mermaid");
    var id = sut.Diagrams.First().Id;

    sut.RemoveDiagram(id);

    Assert.Empty(sut.Diagrams);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void RemoveDiagram_WhenMissing_ThrowsDomainException()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    Assert.Throws<DomainException>(
      () => sut.RemoveDiagram(SubProjectDiagramId.CreateNew()));
  }

  [Fact]
  public void SetStackKey_TrimsAndStores_ClearsOnBlank()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

    sut.SetStackKey("  management  ");
    Assert.Equal("management", sut.StackKey);
    Assert.NotNull(sut.UpdatedAt);

    sut.SetStackKey("   ");
    Assert.Null(sut.StackKey);
  }

  [Fact]
  public void ApplyInstructionSync_UpdatesContentAndProvenance()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddInstruction("cat", "T", "old", 0);
    var id = sut.Instructions.First().Id;
    var prov = new CatalogProvenance(".ai/hr-peoplebudget/stack/x/instructions/t.md", "hash1", DateTime.UtcNow, ECatalogOrigin.File);

    sut.ApplyInstructionSync(id, "novo", prov);

    var ins = sut.Instructions.First();
    Assert.Equal("novo", ins.Content);
    Assert.Equal(prov, ins.Provenance);
  }

  [Fact]
  public void SetInstructionProvenance_KeepsContent()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddInstruction("cat", "T", "conteudo", 0);
    var id = sut.Instructions.First().Id;
    var prov = new CatalogProvenance(".ai/hr-peoplebudget/stack/x/instructions/t.md", "hash2", DateTime.UtcNow, ECatalogOrigin.Portal);

    sut.SetInstructionProvenance(id, prov);

    Assert.Equal("conteudo", sut.Instructions.First().Content);
    Assert.Equal(prov, sut.Instructions.First().Provenance);
  }

  [Fact]
  public void ApplyDiagramSync_UpdatesContentAndProvenance()
  {
    var sut = SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());
    sut.AddDiagram("Arq", "old", "mermaid");
    var id = sut.Diagrams.First().Id;
    var prov = new CatalogProvenance(".ai/hr-peoplebudget/stack/x/diagram/arq.mmd", "hash3", DateTime.UtcNow, ECatalogOrigin.File);

    sut.ApplyDiagramSync(id, "graph TD; A-->B", prov);

    Assert.Equal("graph TD; A-->B", sut.Diagrams.First().Content);
    Assert.Equal(prov, sut.Diagrams.First().Provenance);
  }
}

using PeopleBudget.Orchestrator.Domain.ValueObjects;

// A classe de dominio `Project` colide com o ultimo segmento do namespace de teste
// (`...Aggregates.Project`); usamos alias para referencia-la sem ambiguidade.
using ProjectAggregate = global::PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

public class ProjectTests
{
  private static ProjectAggregate NewProject()
    => ProjectAggregate.Create("Orcamento", "orcamento", "desc", Guid.NewGuid());

  [Fact]
  public void Create_SetsDefaults()
  {
    var by = Guid.NewGuid();

    var sut = ProjectAggregate.Create("Orcamento", "orcamento", "desc do projeto", by);

    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.Equal("Orcamento", sut.Name);
    Assert.Equal("orcamento", sut.Slug);
    Assert.Equal("desc do projeto", sut.Description);
    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.CreatedBy);
    Assert.NotEqual(default(DateTime), sut.CreatedAt);
    Assert.Null(sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
    Assert.Empty(sut.SubProjects);
  }

  [Fact]
  public void Deactivate_SetsInactiveAndStampsUpdatedAt()
  {
    var sut = NewProject();

    sut.Deactivate();

    Assert.False(sut.IsActive);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Update_ReplacesNameAndDescriptionButNotSlug()
  {
    var sut = NewProject();
    var by = Guid.NewGuid();

    sut.Update("Novo Nome", "nova desc", by);

    Assert.Equal("Novo Nome", sut.Name);
    Assert.Equal("nova desc", sut.Description);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
    // Slug e imutavel apos criacao.
    Assert.Equal("orcamento", sut.Slug);
  }

  [Fact]
  public void AddSubProject_AddsAttachesParentAndReturnsChild()
  {
    var sut = NewProject();
    var tech = TechnologyId.CreateNew();
    var by = Guid.NewGuid();

    var sub = sut.AddSubProject("Backend", "BackEnd", "api", tech, "repo/back", by);

    Assert.Single(sut.SubProjects);
    Assert.Equal("Backend", sub.Name);
    Assert.Equal("BackEnd", sub.DisplayName);
    Assert.Equal("api", sub.Description);
    Assert.Equal(tech, sub.TechnologyId);
    Assert.Equal("repo/back", sub.RepoPath);
    Assert.True(sub.IsActive);
    Assert.Equal(by, sub.CreatedBy);
    // AttachProject e chamado dentro de AddSubProject.
    Assert.Equal(sut.Id, sub.ProjectId);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void AddSubProject_WithNullOptionalArgs_FallsBackAndKeepsNulls()
  {
    var sut = NewProject();

    var sub = sut.AddSubProject("Front", null, "ui", null, null, Guid.NewGuid());

    Assert.Equal("Front", sub.DisplayName); // displayName vazio -> usa name
    Assert.Null(sub.TechnologyId);
    Assert.Null(sub.RepoPath);
  }

  [Fact]
  public void UpdateSubProject_ReplacesFieldsAndReAttachesParent()
  {
    var sut = NewProject();
    var sub = sut.AddSubProject("Backend", "BackEnd", "api", null, null, Guid.NewGuid());
    var tech = TechnologyId.CreateNew();
    var by = Guid.NewGuid();

    var updated = sut.UpdateSubProject(sub.Id, "Backend2", "BackEnd2", "api v2", tech, "repo/new", by);

    Assert.Same(sub, updated);
    Assert.Equal("Backend2", updated.Name);
    Assert.Equal("BackEnd2", updated.DisplayName);
    Assert.Equal("api v2", updated.Description);
    Assert.Equal(tech, updated.TechnologyId);
    Assert.Equal("repo/new", updated.RepoPath);
    Assert.Equal(by, updated.UpdatedBy);
    Assert.Equal(sut.Id, updated.ProjectId);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void UpdateSubProject_WhenMissing_Throws()
  {
    var sut = NewProject();

    Assert.Throws<InvalidOperationException>(
      () => sut.UpdateSubProject(SubProjectId.CreateNew(), "x", null, "y", null, null, Guid.NewGuid()));
  }

  [Fact]
  public void DeactivateSubProject_SetsChildInactive()
  {
    var sut = NewProject();
    var sub = sut.AddSubProject("Backend", null, "api", null, null, Guid.NewGuid());

    var result = sut.DeactivateSubProject(sub.Id);

    Assert.False(result.IsActive);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void DeactivateSubProject_WhenMissing_Throws()
  {
    var sut = NewProject();

    Assert.Throws<InvalidOperationException>(
      () => sut.DeactivateSubProject(SubProjectId.CreateNew()));
  }

  [Fact]
  public void AddSubProjectInstruction_DelegatesToChild()
  {
    var sut = NewProject();
    var sub = sut.AddSubProject("Backend", null, "api", null, null, Guid.NewGuid());

    var result = sut.AddSubProjectInstruction(sub.Id, "coding", "Regra 1", "conteudo", 1);

    Assert.Single(result.Instructions);
    var ins = result.Instructions.First();
    Assert.Equal("coding", ins.Category);
    Assert.Equal("Regra 1", ins.Title);
    Assert.Equal("conteudo", ins.Content);
    Assert.Equal(1, ins.Order);
    Assert.Equal(sub.Id, ins.SubProjectId);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void AddSubProjectInstruction_WhenMissing_Throws()
  {
    var sut = NewProject();

    Assert.Throws<InvalidOperationException>(
      () => sut.AddSubProjectInstruction(SubProjectId.CreateNew(), "c", "t", "cont", 1));
  }

  [Fact]
  public void AddSubProjectDiagram_DelegatesToChild()
  {
    var sut = NewProject();
    var sub = sut.AddSubProject("Backend", null, "api", null, null, Guid.NewGuid());

    var result = sut.AddSubProjectDiagram(sub.Id, "Fluxo", "graph TD; A-->B", "mermaid");

    Assert.Single(result.Diagrams);
    var diag = result.Diagrams.First();
    Assert.Equal("Fluxo", diag.Name);
    Assert.Equal("graph TD; A-->B", diag.Content);
    Assert.Equal("mermaid", diag.Format);
    Assert.Equal(sub.Id, diag.SubProjectId);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void AddSubProjectDiagram_WhenMissing_Throws()
  {
    var sut = NewProject();

    Assert.Throws<InvalidOperationException>(
      () => sut.AddSubProjectDiagram(SubProjectId.CreateNew(), "n", "c", "f"));
  }

  [Fact]
  public void HydrateSubProjects_AttachesParentIdToEveryChild()
  {
    var sut = NewProject();
    var s1 = sut.AddSubProject("A", null, "a", null, null, Guid.NewGuid());
    var s2 = sut.AddSubProject("B", null, "b", null, null, Guid.NewGuid());

    sut.HydrateSubProjects();

    Assert.Equal(sut.Id, s1.ProjectId);
    Assert.Equal(sut.Id, s2.ProjectId);
    Assert.All(sut.SubProjects, s => Assert.Equal(sut.Id, s.ProjectId));
  }
}

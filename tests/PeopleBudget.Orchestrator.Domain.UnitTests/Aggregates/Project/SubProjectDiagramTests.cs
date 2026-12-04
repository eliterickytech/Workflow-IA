using PeopleBudget.Orchestrator.Domain.Aggregates.Project;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

// SubProjectDiagram tem construtor `internal`; exercitamos via SubProject.AddDiagram
// (fabrica interna do aggregate), que e o unico caminho de criacao valido.
public class SubProjectDiagramTests
{
  private static SubProject NewSubProject()
    => SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

  [Fact]
  public void Constructor_ViaAddDiagram_SetsAllProperties()
  {
    var sub = NewSubProject();

    sub.AddDiagram("Arquitetura", "conteudo do diagrama", "png");

    Assert.Single(sub.Diagrams);
    var d = sub.Diagrams.First();
    Assert.NotEqual(Guid.Empty, d.Id.Value);
    Assert.Equal(sub.Id, d.SubProjectId);
    Assert.Equal("Arquitetura", d.Name);
    Assert.Equal("conteudo do diagrama", d.Content);
    Assert.Equal("png", d.Format);
  }

  [Fact]
  public void EachDiagram_GetsUniqueId()
  {
    var sub = NewSubProject();

    sub.AddDiagram("A", "c1", "mermaid");
    sub.AddDiagram("B", "c2", "png");

    Assert.Equal(2, sub.Diagrams.Count);
    Assert.Equal(2, sub.Diagrams.Select(x => x.Id).Distinct().Count());
  }
}

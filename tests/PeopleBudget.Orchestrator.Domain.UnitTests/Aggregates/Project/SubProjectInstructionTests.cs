using PeopleBudget.Orchestrator.Domain.Aggregates.Project;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

// SubProjectInstruction tem construtor `internal`; exercitamos via SubProject.AddInstruction
// (fabrica interna do aggregate), que e o unico caminho de criacao valido.
public class SubProjectInstructionTests
{
  private static SubProject NewSubProject()
    => SubProject.Create("Backend", null, "api", null, null, Guid.NewGuid());

  [Fact]
  public void Constructor_ViaAddInstruction_SetsAllProperties()
  {
    var sub = NewSubProject();

    sub.AddInstruction("coding", "Padrao DDD", "sempre use factory", 5);

    Assert.Single(sub.Instructions);
    var ins = sub.Instructions.First();
    Assert.NotEqual(Guid.Empty, ins.Id.Value);
    Assert.Equal(sub.Id, ins.SubProjectId);
    Assert.Equal("coding", ins.Category);
    Assert.Equal("Padrao DDD", ins.Title);
    Assert.Equal("sempre use factory", ins.Content);
    Assert.Equal(5, ins.Order);
  }

  [Fact]
  public void EachInstruction_GetsUniqueId()
  {
    var sub = NewSubProject();

    sub.AddInstruction("a", "t1", "c1", 1);
    sub.AddInstruction("b", "t2", "c2", 2);

    Assert.Equal(2, sub.Instructions.Count);
    Assert.Equal(2, sub.Instructions.Select(x => x.Id).Distinct().Count());
  }
}

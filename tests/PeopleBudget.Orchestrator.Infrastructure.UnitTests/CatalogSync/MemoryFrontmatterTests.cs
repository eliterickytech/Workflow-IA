using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

// RIC-80: parser tolerante do frontmatter das memorias (chaves aninhadas sob
// metadata: caem no mesmo dicionario plano).
public class MemoryFrontmatterTests
{
  private const string Sample =
    "---\n" +
    "name: catalog-sync-ric63\n" +
    "description: \"RIC-63 = sincronizador .ai/ <-> Mongo; verdade por familia\"\n" +
    "metadata: \n" +
    "  node_type: memory\n" +
    "  type: project\n" +
    "  originSessionId: 5cca5228-6366-470a-a5de-e09beb9c57a2\n" +
    "---\n\n" +
    "corpo da memoria\n";

  [Fact]
  public void Parse_ExtractsAllFields()
  {
    var fm = MemoryFrontmatter.Parse(Sample);

    Assert.Equal("RIC-63 = sincronizador .ai/ <-> Mongo; verdade por familia", fm.Description);
    Assert.Equal(EMemoryType.Project, fm.Type);
    Assert.Equal("memory", fm.NodeType);
    Assert.Equal("5cca5228-6366-470a-a5de-e09beb9c57a2", fm.OriginSessionId);
  }

  [Theory]
  [InlineData("user", EMemoryType.User)]
  [InlineData("feedback", EMemoryType.Feedback)]
  [InlineData("project", EMemoryType.Project)]
  [InlineData("reference", EMemoryType.Reference)]
  [InlineData("PROJECT", EMemoryType.Project)]
  [InlineData("desconhecido", EMemoryType.Project)]
  [InlineData(null, EMemoryType.Project)]
  public void ParseType_MapsOrFallsBackToProject(string? raw, EMemoryType expected)
    => Assert.Equal(expected, MemoryFrontmatter.ParseType(raw));

  [Fact]
  public void Parse_NoFrontmatter_ReturnsDefaults()
  {
    var fm = MemoryFrontmatter.Parse("sem frontmatter aqui\n\ncorpo");

    Assert.Null(fm.Description);
    Assert.Equal(EMemoryType.Project, fm.Type);
    Assert.Null(fm.NodeType);
    Assert.Null(fm.OriginSessionId);
  }
}

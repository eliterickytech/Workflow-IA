using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// O catalogo de selecao nao tem texto digitado: titulo, "quando usar" e fases saem do cadastro,
/// e a chave e gerada do nome uma unica vez.
/// </summary>
public class WorkflowCatalogTests
{
  private static WorkflowAggregate NewWorkflow(string name, string description = "descricao do cadastro")
    => WorkflowAggregate.Create(name, description, EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());

  [Theory]
  [InlineData("SDD - Fullstack", "sdd-fullstack")]
  [InlineData("Basico Frontend", "basico-frontend")]
  [InlineData("Ação Rápida", "acao-rapida")]
  [InlineData("  --Teste!!  ", "teste")]
  [InlineData("***", "workflow")]
  public void CatalogKeyFrom_GeraChaveAsciiMinusculaSemSimbolos(string name, string expected)
    => Assert.Equal(expected, WorkflowAggregate.CatalogKeyFrom(name));

  [Fact]
  public void Create_GeraAChaveDoNome()
  {
    var workflow = NewWorkflow("Basico Frontend");

    Assert.Equal("basico-frontend", workflow.CatalogKey);
  }

  /// <summary>Renomear troca o titulo exibido, mas a chave que hooks e skills citam fica.</summary>
  [Fact]
  public void Rename_NaoMudaAChave()
  {
    var workflow = NewWorkflow("Basico Backend");
    var key = workflow.CatalogKey;

    workflow.Update("Backend com ISSUE", "nova descricao", false, false, false);

    Assert.Equal(key, workflow.CatalogKey);
  }

  [Fact]
  public void TituloQuandoUsarEFasesSaemDoCadastro()
  {
    var workflow = NewWorkflow("Basico Backend", "Workflow simples, agente unico.");
    workflow.AddStep(AgentId.CreateNew(), "ProductOwnerFinal", 2);
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 1);

    Assert.Equal("Basico Backend", workflow.CatalogTitle);
    Assert.Equal("Workflow simples, agente unico.", workflow.CatalogUseWhen);
    Assert.Equal(new[] { "ExpertDeveloper", "ProductOwnerFinal" }, workflow.CatalogPhases);
  }

  [Fact]
  public void Fases_SemGrafo_SaoVazias()
  {
    var workflow = NewWorkflow("Basico Frontend");

    Assert.Empty(workflow.CatalogPhases);
  }
}

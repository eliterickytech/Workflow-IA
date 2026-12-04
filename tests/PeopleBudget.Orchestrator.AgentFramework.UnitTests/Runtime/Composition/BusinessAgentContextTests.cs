using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// Agente de negocio nao recebe indice de codigo (RIC-234).
///
/// <para>O `REPOSITORY INDEX` do ProductOwner listava 25 arquivos `.cs` e o
/// `RELEVANT KNOWLEDGE` trazia `Startup.cs` e `MediatorModule` — para um papel cujo proprio
/// guardrail diz "Negocio, nao tecnica: nao propor solucao tecnica (endpoints, classes,
/// queries, schema)". Entregavamos exatamente o que proibimos ele de usar.</para>
/// </summary>
public class BusinessAgentContextTests
{
  private static ExecutionWorkspaceInfo Workspace()
    => new("root", "src", @"C:\repo", "DRH-1", "art", "logs", @"C:\out\DRH-1", @"C:\kb");

  private static IRepositoryContextProvider Provider()
  {
    var provider = Substitute.For<IRepositoryContextProvider>();
    provider
      .BuildContextAsync(Arg.Any<ExecutionWorkspaceInfo>(), Arg.Any<string>(),
        Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns("- Domain/Services/SimulationManagementService.cs");
    return provider;
  }

  [Fact]
  public async Task AgenteDeCodigo_ShouldReceberOIndice()
  {
    var section = await PromptSections.BuildRepositoryContextSectionAsync(
      Provider(), Workspace(), "DRH-1", ["Management"], NullLogger.Instance, default);

    Assert.Contains("REPOSITORY INDEX", section);
    Assert.Contains("SimulationManagementService.cs", section);
  }

  [Fact]
  public async Task AgenteDeNegocio_ShouldNaoReceberOIndice()
  {
    var section = await PromptSections.BuildRepositoryContextSectionAsync(
      Provider(), Workspace(), "DRH-1", ["Management"], NullLogger.Instance, default,
      includeRepositoryIndex: false);

    Assert.DoesNotContain("REPOSITORY INDEX", section);
    Assert.DoesNotContain(".cs", section);
  }

  /// <summary>O `WORKSPACE` continua indo: ele precisa saber ONDE gravar a entrega, e isso nao
  /// e informacao tecnica de codigo.</summary>
  [Fact]
  public async Task AgenteDeNegocio_ShouldContinuarSabendoOndeGravar()
  {
    var section = await PromptSections.BuildRepositoryContextSectionAsync(
      Provider(), Workspace(), "DRH-1", ["Management"], NullLogger.Instance, default,
      includeRepositoryIndex: false);

    Assert.Contains("WORKSPACE", section);
    Assert.Contains(@"C:\out\DRH-1", section);
  }
}

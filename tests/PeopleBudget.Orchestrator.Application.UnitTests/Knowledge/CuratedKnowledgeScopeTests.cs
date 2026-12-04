using PeopleBudget.Orchestrator.Application.Commands.ExecutionMemories;
using PeopleBudget.Orchestrator.Application.Commands.Playbooks;
using PeopleBudget.Orchestrator.Application.Commands.SolutionPatterns;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PlaybookAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Playbook.Playbook;
using PatternAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.SolutionPattern.SolutionPattern;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Knowledge;

public class CuratedKnowledgeScopeTests
{
  private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
  private readonly Guid _project = Guid.NewGuid();

  public CuratedKnowledgeScopeTests()
    => _user.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { _project }));

  [Fact]
  public async Task Playbook_UpdateOutsideScope_DoesNotWrite()
  {
    var repository = Substitute.For<IPlaybookRepository>();
    var foreign = PlaybookAggregate.Create(Guid.NewGuid(), "Outro projeto", null, null,
      new[] { "Validar" }, null, null, null, Guid.NewGuid());
    repository.GetByIdAsync(foreign.Id, Arg.Any<CancellationToken>()).Returns(foreign);
    var handler = new PlaybookHandlers(repository, _user);

    var result = await handler.Handle(new UpdatePlaybookCommand(foreign.Id, _project,
      new UpdatePlaybookRequest(Title: "Alterado"), Guid.NewGuid()), CancellationToken.None);

    Assert.Null(result);
    Assert.Equal("Outro projeto", foreign.Title);
    await repository.DidNotReceive().UpdateAsync(Arg.Any<PlaybookAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Pattern_DeleteOutsideScope_DoesNotArchive()
  {
    var repository = Substitute.For<ISolutionPatternRepository>();
    var foreign = PatternAggregate.Create(Guid.NewGuid(), "Outro projeto", "Problema", "Solucao",
      null, null, null, null, Guid.NewGuid());
    repository.GetByIdAsync(foreign.Id, Arg.Any<CancellationToken>()).Returns(foreign);
    var handler = new SolutionPatternHandlers(repository, _user);

    var result = await handler.Handle(new DeleteSolutionPatternCommand(foreign.Id, _project, Guid.NewGuid()), CancellationToken.None);

    Assert.False(result);
    Assert.True(foreign.IsActive);
    await repository.DidNotReceive().UpdateAsync(Arg.Any<PatternAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Memory_CurationOutsideScope_DoesNotReachCurator()
  {
    var reader = Substitute.For<IExecutionMemoryReader>();
    var curator = Substitute.For<IRagMemoryCurator>();
    var foreign = new ExecutionMemoryRecord { Id = Guid.NewGuid(), ProjectId = Guid.NewGuid() };
    reader.GetByIdAsync(foreign.Id, Arg.Any<CancellationToken>()).Returns(foreign);
    var handler = new ExecutionMemoryHandlers(reader, curator, _user);

    var result = await handler.Handle(new CurateExecutionMemoryCommand(foreign.Id, _project,
      ExecutionMemoryCuration.Discard), CancellationToken.None);

    Assert.Null(result);
    await curator.DidNotReceive().DiscardAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Playbook_CanArchiveAndReactivateKeepingSteps()
  {
    var repository = Substitute.For<IPlaybookRepository>();
    var playbook = PlaybookAggregate.Create(_project, "Reprocessar lote", "Recuperar integracao", null,
      new[] { "Consultar lote", "Conferir resultado" }, null, "ric-282", null, Guid.NewGuid());
    repository.GetByIdAsync(playbook.Id, Arg.Any<CancellationToken>()).Returns(playbook);
    var handler = new PlaybookHandlers(repository, _user);

    Assert.True(await handler.Handle(new DeletePlaybookCommand(playbook.Id, _project, Guid.NewGuid()), CancellationToken.None));
    Assert.False(playbook.IsActive);
    var restored = await handler.Handle(new UpdatePlaybookCommand(playbook.Id, _project,
      new UpdatePlaybookRequest(IsActive: true), Guid.NewGuid()), CancellationToken.None);

    Assert.True(restored!.IsActive);
    Assert.Equal("RIC-282", restored.SourceIssue);
    Assert.Equal("Recuperar integracao", restored.Objective);
    Assert.Equal(new[] { "Consultar lote", "Conferir resultado" }, restored.Steps);
  }
}

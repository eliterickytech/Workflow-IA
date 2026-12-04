using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Agents;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo pro aggregate: evita colisao com o segmento de namespace "Agent".
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Agents;

// Cobre os handlers de Queries/Agents: GetById (found/not-found) e
// ListAgents (sempre ActiveAgentSpecification).
public class AgentQueryHandlersTests
{
  private readonly IAgentRepository _repository = Substitute.For<IAgentRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private static AgentAggregate NewAgent()
    => AgentAggregate.Create("Analista", "Agente de analise", Guid.NewGuid());

  private static AgentAggregate AgentForProject(Guid? projectId)
  {
    var a = NewAgent();
    if (projectId is Guid pid) a.AssignProject(pid, Guid.NewGuid());
    return a;
  }

  // ---- GetAgentByIdQueryHandler ----

  [Fact]
  public async Task GetById_WhenFound_ReturnsDto()
  {
    var agent = NewAgent();
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    var handler = new GetAgentByIdQueryHandler(_repository, _currentUser);

    var dto = await handler.Handle(new GetAgentByIdQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(agent.Id.Value.ToString(), dto.Id);
    Assert.Equal("Analista", dto.Name);
  }

  [Fact]
  public async Task GetById_WhenMissing_ThrowsAgentNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns((AgentAggregate?)null);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    var handler = new GetAgentByIdQueryHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new GetAgentByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_AgentOfForeignProject_ThrowsAgentNotFound()
  {
    var agent = AgentForProject(Guid.NewGuid());
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { Guid.NewGuid() }));
    var handler = new GetAgentByIdQueryHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new GetAgentByIdQuery(agent.Id.Value.ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_FiltersForeignProjectBlocks_KeepsSharedAndOwn()
  {
    var projectA = Guid.NewGuid();
    var agent = NewAgent();
    agent.AddInstruction("instructions", "conteudo shared", 1);
    agent.AddInstruction("instructions", "overlay do projeto A", 2, projectA);
    agent.AddInstruction("instructions", "overlay de outro projeto", 3, Guid.NewGuid());
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { projectA }));
    var handler = new GetAgentByIdQueryHandler(_repository, _currentUser);

    var dto = await handler.Handle(new GetAgentByIdQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(2, dto.Instructions.Count);
    Assert.DoesNotContain(dto.Instructions, i => i.Content == "overlay de outro projeto");
  }

  // ---- ListAgentsQueryHandler ----

  [Fact]
  public async Task List_WithoutRole_UsesActiveSpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<AgentAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<AgentAggregate> { NewAgent() });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    var handler = new ListAgentsQueryHandler(_repository, _currentUser);

    var result = await handler.Handle(new ListAgentsQuery(), CancellationToken.None);

    Assert.Single(result);
    await _repository.Received(1).FindAsync(Arg.Any<ActiveAgentSpecification>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_AsNonAdmin_ReturnsProjectAndSharedAgents_ExcludesForeign()
  {
    var projectA = Guid.NewGuid();
    var shared = AgentForProject(null);          // compartilhado (ProjectId null)
    var mine = AgentForProject(projectA);         // do projeto acessivel
    var foreign = AgentForProject(Guid.NewGuid()); // de outro projeto
    _repository.FindAsync(Arg.Any<ISpecification<AgentAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<AgentAggregate> { shared, mine, foreign });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { projectA }));
    var handler = new ListAgentsQueryHandler(_repository, _currentUser);

    var result = await handler.Handle(new ListAgentsQuery(), CancellationToken.None);

    // Compartilhado + do projeto aparecem; o de outro projeto nao vaza.
    Assert.Equal(2, result.Count);
  }
}

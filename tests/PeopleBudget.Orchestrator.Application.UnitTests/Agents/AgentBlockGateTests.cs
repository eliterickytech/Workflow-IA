using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Agents;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Agents;

/// <summary>Gates de escrita dos handlers de bloco (RIC-97): admin de projeto e
/// carimbado com o projeto ativo (pedido ignorado), bloco shared e read-only
/// fora do Administrador Global, e a resposta de mutacao nao vaza blocos de
/// outros projetos.</summary>
public class AgentBlockGateTests
{
  private readonly IAgentRepository _repository = Substitute.For<IAgentRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly Guid _activeProject = Guid.NewGuid();

  private static AgentAggregate NewAgent()
    => AgentAggregate.Create("Analista", "Agente de analise", Guid.NewGuid());

  private void AsProjectAdmin()
  {
    _currentUser.IsGlobalAdmin.Returns(false);
    _currentUser.IsProjectAdmin.Returns(true);
    _currentUser.ActiveProjectId.Returns(_activeProject);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { _activeProject }));
  }

  private void AsGlobalAdmin()
  {
    _currentUser.IsGlobalAdmin.Returns(true);
    _currentUser.IsProjectAdmin.Returns(true);
    _currentUser.ActiveProjectId.Returns((Guid?)null);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
  }

  private void StubFound(AgentAggregate agent)
    => _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);

  [Fact]
  public async Task AddInstruction_AsProjectAdmin_StampsActiveProject_IgnoresRequested()
  {
    var agent = NewAgent();
    StubFound(agent);
    AsProjectAdmin();
    var handler = new AddInstructionCommandHandler(_repository, _currentUser);
    var req = new AddInstructionRequest("instructions", "conteudo", 1, Guid.NewGuid().ToString());

    await handler.Handle(new AddInstructionCommand(agent.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Equal(_activeProject, agent.Instructions.Single().ProjectId);
  }

  [Fact]
  public async Task AddInstruction_AsGlobalAdmin_NullRequested_CreatesSharedBlock()
  {
    var agent = NewAgent();
    StubFound(agent);
    AsGlobalAdmin();
    var handler = new AddInstructionCommandHandler(_repository, _currentUser);
    var req = new AddInstructionRequest("instructions", "conteudo", 1);

    await handler.Handle(new AddInstructionCommand(agent.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Null(agent.Instructions.Single().ProjectId);
  }

  [Fact]
  public async Task RemoveInstruction_SharedBlock_AsProjectAdmin_Throws()
  {
    var agent = NewAgent();
    agent.AddInstruction("instructions", "shared", 1);
    StubFound(agent);
    AsProjectAdmin();
    var handler = new RemoveAgentInstructionCommandHandler(_repository, _currentUser);
    var instructionId = agent.Instructions.Single().Id.Value.ToString();

    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => handler.Handle(
      new RemoveAgentInstructionCommand(agent.Id.Value.ToString(), instructionId), CancellationToken.None));
  }

  [Fact]
  public async Task RemoveInstruction_OwnProjectBlock_AsProjectAdmin_Succeeds()
  {
    var agent = NewAgent();
    agent.AddInstruction("instructions", "overlay", 1, _activeProject);
    StubFound(agent);
    AsProjectAdmin();
    var handler = new RemoveAgentInstructionCommandHandler(_repository, _currentUser);
    var instructionId = agent.Instructions.Single().Id.Value.ToString();

    await handler.Handle(
      new RemoveAgentInstructionCommand(agent.Id.Value.ToString(), instructionId), CancellationToken.None);

    Assert.Empty(agent.Instructions);
  }

  [Fact]
  public async Task RemoveSkill_SharedDefault_AsProjectAdmin_Throws()
  {
    var agent = NewAgent();
    agent.AssignSkill(SkillId.CreateNew());
    StubFound(agent);
    AsProjectAdmin();
    var handler = new RemoveAgentSkillCommandHandler(_repository, _currentUser);
    var agentSkillId = agent.Skills.Single().Id.Value.ToString();

    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => handler.Handle(
      new RemoveAgentSkillCommand(agent.Id.Value.ToString(), agentSkillId), CancellationToken.None));
  }

  [Fact]
  public async Task UpdateSharedAgent_AsProjectAdmin_Throws()
  {
    var agent = NewAgent();
    StubFound(agent);
    AsProjectAdmin();
    var handler = new UpdateAgentCommandHandler(_repository, _currentUser);
    var req = new UpdateAgentRequest("NovoNome", "NovaDesc");

    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => handler.Handle(
      new UpdateAgentCommand(agent.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task MutationResponse_DoesNotLeakForeignProjectBlocks()
  {
    var agent = NewAgent();
    agent.AddInstruction("instructions", "de outro projeto", 1, Guid.NewGuid());
    StubFound(agent);
    AsProjectAdmin();
    var handler = new AddInstructionCommandHandler(_repository, _currentUser);
    var req = new AddInstructionRequest("instructions", "meu overlay", 2);

    var dto = await handler.Handle(
      new AddInstructionCommand(agent.Id.Value.ToString(), req), CancellationToken.None);

    var block = Assert.Single(dto.Instructions);
    Assert.Equal("meu overlay", block.Content);
  }
}

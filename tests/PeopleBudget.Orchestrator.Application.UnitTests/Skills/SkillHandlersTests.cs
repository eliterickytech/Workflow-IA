using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Skills;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Skills;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Skills;

// EXEMPLAR da Fase 2: handler MediatR com repositorio mockado (NSubstitute),
// verificando efeito colateral de persistencia + mapeamento para DTO.
public class SkillHandlersTests
{
  private readonly ISkillRepository _repository = Substitute.For<ISkillRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public SkillHandlersTests()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.IsGlobalAdmin.Returns(true);
  }

  private static CreateSkillRequest NewRequest(List<CreateSkillParameterRequest>? parameters = null)
    => new("Buscar TDN", null, "consulta TDN", ESkillCategory.Knowledge, null, parameters);

  [Fact]
  public async Task Create_PersistsSkillAndReturnsDto()
  {
    var handler = new CreateSkillCommandHandler(_repository, _currentUser);
    var actor = Guid.NewGuid();

    var dto = await handler.Handle(new CreateSkillCommand(NewRequest(), actor), CancellationToken.None);

    await _repository.Received(1).AddAsync(Arg.Any<Skill>(), Arg.Any<CancellationToken>());
    Assert.Equal("Buscar TDN", dto.Name);
    Assert.Equal(ESkillCategory.Knowledge, dto.Category);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
  }

  [Fact]
  public async Task Create_WithDisplayNameContentAndParameters_MapsThem()
  {
    var handler = new CreateSkillCommandHandler(_repository, _currentUser);
    // Pos-refactor: a skill nao configura mais binding MCP na criacao; carrega
    // displayName + content (SKILL.md) e a lista de parametros.
    var req = new CreateSkillRequest(
      "MCP skill", "Skill de MCP", "desc", ESkillCategory.Knowledge, "conteudo markdown",
      new List<CreateSkillParameterRequest> { new("path", "string", true, null, "caminho") });

    var dto = await handler.Handle(new CreateSkillCommand(req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Skill de MCP", dto.DisplayName);
    Assert.Equal("conteudo markdown", dto.Content);
    Assert.Single(dto.Parameters);
  }

  [Fact]
  public async Task Deactivate_WhenFound_DeactivatesAndUpdates()
  {
    var skill = Skill.Create("s", "d", ESkillCategory.Knowledge, Guid.NewGuid());
    _repository.GetByIdAsync(Arg.Any<SkillId>(), Arg.Any<CancellationToken>()).Returns(skill);
    var handler = new DeactivateSkillCommandHandler(_repository, _currentUser);

    var dto = await handler.Handle(new DeactivateSkillCommand(skill.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.IsActive);
    await _repository.Received(1).UpdateAsync(skill, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Deactivate_WhenMissing_ThrowsSkillNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<SkillId>(), Arg.Any<CancellationToken>())
      .Returns((Skill?)null);
    var handler = new DeactivateSkillCommandHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<Domain.Exceptions.SkillNotFoundException>(
      () => handler.Handle(new DeactivateSkillCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task List_WithoutCategory_UsesActiveSpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<Skill>>(), Arg.Any<CancellationToken>())
      .Returns(new List<Skill> { Skill.Create("s", "d", ESkillCategory.Knowledge, Guid.NewGuid()) });
    var handler = new ListSkillsQueryHandler(_repository, _currentUser);

    var result = await handler.Handle(new ListSkillsQuery(), CancellationToken.None);

    Assert.Single(result);
    await _repository.Received(1).FindAsync(Arg.Any<ActiveSkillSpecification>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WithValidCategory_UsesCategorySpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<Skill>>(), Arg.Any<CancellationToken>())
      .Returns(new List<Skill>());
    var handler = new ListSkillsQueryHandler(_repository, _currentUser);

    _ = await handler.Handle(new ListSkillsQuery(ESkillCategory.Knowledge.ToString()), CancellationToken.None);

    await _repository.Received(1).FindAsync(Arg.Any<SkillByCategorySpecification>(), Arg.Any<CancellationToken>());
  }
}

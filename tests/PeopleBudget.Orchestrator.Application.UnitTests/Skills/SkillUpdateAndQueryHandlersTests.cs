using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Skills;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Skills;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo p/ evitar colisao entre o tipo Skill e o segmento do namespace.
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Skills;

// Complementa SkillHandlersTests.cs (Create/Deactivate/List) cobrindo Update,
// GetById e o ramo de categoria INVALIDA do List — sem duplicar o exemplar.
public class SkillUpdateAndQueryHandlersTests
{
  private readonly ISkillRepository _repository = Substitute.For<ISkillRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public SkillUpdateAndQueryHandlersTests()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.IsGlobalAdmin.Returns(true);
  }

  private static SkillAggregate NewSkill()
    => SkillAggregate.Create("orig", "desc", ESkillCategory.Knowledge, Guid.NewGuid());

  [Fact]
  public async Task Update_WhenFound_UpdatesFieldsAndPersists()
  {
    var skill = NewSkill();
    _repository.GetByIdAsync(Arg.Any<SkillId>(), Arg.Any<CancellationToken>()).Returns(skill);
    var handler = new UpdateSkillCommandHandler(_repository, _currentUser);
    var req = new UpdateSkillRequest("novo", "Novo Nome", "nova desc", ESkillCategory.DevOps, "conteudo novo");

    var dto = await handler.Handle(new UpdateSkillCommand(skill.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Equal("novo", dto.Name);
    Assert.Equal("Novo Nome", dto.DisplayName);
    Assert.Equal(ESkillCategory.DevOps, dto.Category);
    Assert.Equal("conteudo novo", dto.Content);
    await _repository.Received(1).UpdateAsync(skill, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenMissing_ThrowsSkillNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<SkillId>(), Arg.Any<CancellationToken>()).Returns((SkillAggregate?)null);
    var handler = new UpdateSkillCommandHandler(_repository, _currentUser);
    var req = new UpdateSkillRequest("x", null, "y", ESkillCategory.Knowledge, null);

    await Assert.ThrowsAsync<SkillNotFoundException>(
      () => handler.Handle(new UpdateSkillCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_WhenFound_ReturnsDto()
  {
    var skill = NewSkill();
    _repository.GetByIdAsync(Arg.Any<SkillId>(), Arg.Any<CancellationToken>()).Returns(skill);
    var handler = new GetSkillByIdQueryHandler(_repository, _currentUser);

    var dto = await handler.Handle(new GetSkillByIdQuery(skill.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal("orig", dto.Name);
  }

  [Fact]
  public async Task GetById_WhenMissing_ThrowsSkillNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<SkillId>(), Arg.Any<CancellationToken>()).Returns((SkillAggregate?)null);
    var handler = new GetSkillByIdQueryHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<SkillNotFoundException>(
      () => handler.Handle(new GetSkillByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task List_WithInvalidCategory_FallsBackToActiveSpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<SkillAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<SkillAggregate>());
    var handler = new ListSkillsQueryHandler(_repository, _currentUser);

    // Categoria nao-nula porem invalida: TryParse falha -> ActiveSkillSpecification.
    _ = await handler.Handle(new ListSkillsQuery("categoria-inexistente"), CancellationToken.None);

    await _repository.Received(1).FindAsync(Arg.Any<ActiveSkillSpecification>(), Arg.Any<CancellationToken>());
  }
}

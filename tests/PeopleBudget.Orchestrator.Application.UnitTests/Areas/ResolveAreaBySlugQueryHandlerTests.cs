using PeopleBudget.Orchestrator.Application.Queries.Areas;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Areas;

public class ResolveAreaBySlugQueryHandlerTests
{
  private readonly IProjectRepository _repository = Substitute.For<IProjectRepository>();

  private ResolveAreaBySlugQueryHandler Handler() => new(_repository);

  private static ProjectAggregate NewArea(string slug = "financeiro")
    => ProjectAggregate.Create("Financeiro", slug, "Area financeira", Guid.NewGuid());

  [Fact]
  public async Task ActiveArea_ReturnsContext()
  {
    var area = NewArea();
    _repository.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(area);

    var dto = await Handler().Handle(new ResolveAreaBySlugQuery("financeiro"), CancellationToken.None);

    Assert.NotNull(dto);
    Assert.Equal("Financeiro", dto!.Name);
    Assert.Equal("financeiro", dto.Slug);
    Assert.Equal("Area financeira", dto.Description);
    Assert.Equal(area.Id.Value.ToString(), dto.Id);
  }

  [Fact]
  public async Task UnknownSlug_ReturnsNull()
  {
    _repository.GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((ProjectAggregate?)null);

    var dto = await Handler().Handle(new ResolveAreaBySlugQuery("inexistente"), CancellationToken.None);

    Assert.Null(dto);
  }

  [Fact]
  public async Task InactiveArea_ReturnsNull_SameAsUnknown()
  {
    var area = NewArea();
    area.Deactivate();
    _repository.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(area);

    var dto = await Handler().Handle(new ResolveAreaBySlugQuery("financeiro"), CancellationToken.None);

    Assert.Null(dto);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task BlankSlug_ReturnsNull_WithoutHittingRepository(string slug)
  {
    var dto = await Handler().Handle(new ResolveAreaBySlugQuery(slug), CancellationToken.None);

    Assert.Null(dto);
    await _repository.DidNotReceive().GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task NormalizesSlugBeforeLookup()
  {
    var area = NewArea();
    _repository.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(area);

    var dto = await Handler().Handle(new ResolveAreaBySlugQuery("  FINANCEIRO  "), CancellationToken.None);

    Assert.NotNull(dto);
    await _repository.Received(1).GetBySlugAsync("financeiro", Arg.Any<CancellationToken>());
  }
}

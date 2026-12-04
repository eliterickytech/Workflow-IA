using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.PromptTemplates;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.PromptTemplates;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo p/ evitar colisao entre o tipo e o segmento do namespace.
using PromptTemplateAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate.PromptTemplate;

namespace PeopleBudget.Orchestrator.Application.UnitTests.PromptTemplates;

// Cobre Create (com defaults de groupBy/version), ListActive e GetById (achado +
// nao encontrado) dos templates de prompt.
public class PromptTemplateHandlersTests
{
  private readonly IPromptTemplateRepository _repo = Substitute.For<IPromptTemplateRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public PromptTemplateHandlersTests()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.IsGlobalAdmin.Returns(true);
  }

  [Fact]
  public async Task Create_NullOptionalsAndVersion_UsesDefaultsAndPersists()
  {
    var handler = new CreatePromptTemplateCommandHandler(_repo, _currentUser);
    var req = new CreatePromptTemplateRequest("Tpl", "corpo", null, null, null, null, null);
    var createdBy = Guid.NewGuid();

    var dto = await handler.Handle(new CreatePromptTemplateCommand(req, createdBy), CancellationToken.None);

    Assert.Equal("Tpl", dto.Name);
    Assert.Equal("Tpl", dto.DisplayName);
    Assert.Equal("corpo", dto.Content);
    Assert.Equal("v1", dto.Version);
    Assert.Equal(string.Empty, dto.GroupBy);
    Assert.Equal(createdBy.ToString(), dto.CreatedBy);
    Assert.Null(dto.UpdatedBy);
    Assert.True(dto.IsActive);
    await _repo.Received(1).AddAsync(Arg.Any<PromptTemplateAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Create_WithGroupByAndVersion_MapsThem()
  {
    var handler = new CreatePromptTemplateCommandHandler(_repo, _currentUser);
    var req = new CreatePromptTemplateRequest("Tpl", "corpo", null, "ask-ai", null, null, "v3");

    var dto = await handler.Handle(new CreatePromptTemplateCommand(req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("ask-ai", dto.GroupBy);
    Assert.Equal("v3", dto.Version);
  }

  [Fact]
  public async Task ListActive_ReturnsMappedTemplates()
  {
    _repo.ListActiveAsync(Arg.Any<CancellationToken>())
      .Returns(new List<PromptTemplateAggregate>
      {
        PromptTemplateAggregate.Create("A", "c", Guid.NewGuid(), version: "v1"),
        PromptTemplateAggregate.Create("B", "c", Guid.NewGuid(), version: "v2"),
      });
    var handler = new ListPromptTemplatesQueryHandler(_repo, _currentUser);

    var res = await handler.Handle(new ListPromptTemplatesQuery(), CancellationToken.None);

    Assert.Equal(2, res.Count);
  }

  [Fact]
  public async Task GetById_Found_ReturnsDto()
  {
    _repo.GetByIdAsync(Arg.Any<PromptTemplateId>(), Arg.Any<CancellationToken>())
      .Returns(PromptTemplateAggregate.Create("A", "c", Guid.NewGuid(), version: "v1"));
    var handler = new GetPromptTemplateByIdQueryHandler(_repo, _currentUser);

    var res = await handler.Handle(new GetPromptTemplateByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None);

    Assert.Equal("A", res.Name);
  }

  [Fact]
  public async Task ListActive_NonGlobalAdmin_HidesSharedTemplates()
  {
    var projectId = Guid.NewGuid();
    var shared = PromptTemplateAggregate.Create("_shared/templates/a.md", "c", Guid.NewGuid(), version: "v1");
    var owned = PromptTemplateAggregate.Create("projeto/templates/b.md", "c", Guid.NewGuid(), version: "v1");
    owned.AssignProject(projectId, Guid.NewGuid());
    _repo.ListActiveAsync(Arg.Any<CancellationToken>())
      .Returns(new List<PromptTemplateAggregate> { shared, owned });
    _currentUser.IsGlobalAdmin.Returns(false);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { projectId }));
    var handler = new ListPromptTemplatesQueryHandler(_repo, _currentUser);

    var res = await handler.Handle(new ListPromptTemplatesQuery(), CancellationToken.None);

    var only = Assert.Single(res);
    Assert.Equal("projeto/templates/b.md", only.Name);
    Assert.Equal(projectId, only.ProjectId);
  }

  [Fact]
  public async Task ListActive_GlobalAdmin_SeesSharedAndProjectTemplates()
  {
    var owned = PromptTemplateAggregate.Create("projeto/templates/b.md", "c", Guid.NewGuid(), version: "v1");
    owned.AssignProject(Guid.NewGuid(), Guid.NewGuid());
    _repo.ListActiveAsync(Arg.Any<CancellationToken>())
      .Returns(new List<PromptTemplateAggregate>
      {
        PromptTemplateAggregate.Create("_shared/templates/a.md", "c", Guid.NewGuid(), version: "v1"),
        owned,
      });
    var handler = new ListPromptTemplatesQueryHandler(_repo, _currentUser);

    var res = await handler.Handle(new ListPromptTemplatesQuery(), CancellationToken.None);

    Assert.Equal(2, res.Count);
    Assert.Contains(res, t => t.ProjectId is null);
  }

  [Fact]
  public async Task GetById_SharedTemplate_NonGlobalAdmin_ThrowsForbidden()
  {
    _repo.GetByIdAsync(Arg.Any<PromptTemplateId>(), Arg.Any<CancellationToken>())
      .Returns(PromptTemplateAggregate.Create("_shared/templates/a.md", "c", Guid.NewGuid(), version: "v1"));
    _currentUser.IsGlobalAdmin.Returns(false);
    var handler = new GetPromptTemplateByIdQueryHandler(_repo, _currentUser);

    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(
      () => handler.Handle(new GetPromptTemplateByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_ProjectTemplate_NonGlobalAdmin_ReturnsDto()
  {
    var owned = PromptTemplateAggregate.Create("projeto/templates/b.md", "c", Guid.NewGuid(), version: "v1");
    owned.AssignProject(Guid.NewGuid(), Guid.NewGuid());
    _repo.GetByIdAsync(Arg.Any<PromptTemplateId>(), Arg.Any<CancellationToken>()).Returns(owned);
    _currentUser.IsGlobalAdmin.Returns(false);
    var handler = new GetPromptTemplateByIdQueryHandler(_repo, _currentUser);

    var res = await handler.Handle(new GetPromptTemplateByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None);

    Assert.Equal("projeto/templates/b.md", res.Name);
  }

  [Fact]
  public async Task GetById_NotFound_Throws()
  {
    _repo.GetByIdAsync(Arg.Any<PromptTemplateId>(), Arg.Any<CancellationToken>())
      .Returns((PromptTemplateAggregate?)null);
    var handler = new GetPromptTemplateByIdQueryHandler(_repo, _currentUser);

    await Assert.ThrowsAsync<PromptTemplateNotFoundException>(
      () => handler.Handle(new GetPromptTemplateByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }
}

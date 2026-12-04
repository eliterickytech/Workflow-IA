using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Commands.SpecAssistant;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.SpecAssistant;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.SpecAssistant;

/// <summary>Cobre os handlers extraidos do SpecAssistantController (RIC-99,
/// frente 1): leitura via repositorio para DTO e o upsert de rascunho com split
/// de documentos no modo tecnico.</summary>
public class SpecAssistantHandlersTests
{
  private readonly ISpecRefinementRepository _refinements = Substitute.For<ISpecRefinementRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private static SpecRefinement NewSpec(
    string? issueKey = "RIC-1", ESpecRefinementMode mode = ESpecRefinementMode.Business)
    => new()
    {
      IssueKey = issueKey,
      Mode = mode,
      Certainty = 50,
      Artifact = "artefato",
      Conversation = new List<SpecMessage> { new() { Role = "po", Content = "oi", At = DateTime.UtcNow } },
    };

  [Fact]
  public async Task Draft_WhenFound_NormalizesKeyAndReturnsDto()
  {
    var spec = NewSpec();
    _refinements.GetByIssueAsync("RIC-1", ESpecRefinementMode.Business, Arg.Any<CancellationToken>())
      .Returns(spec);
    var handler = new GetSpecRefinementDraftQueryHandler(_refinements);

    var dto = await handler.Handle(
      new GetSpecRefinementDraftQuery(" ric-1 ", ESpecRefinementMode.Business), CancellationToken.None);

    Assert.NotNull(dto);
    Assert.Equal("RIC-1", dto!.IssueKey);
  }

  [Fact]
  public async Task Draft_WhenMissing_ReturnsNull()
  {
    _refinements.GetByIssueAsync(Arg.Any<string>(), Arg.Any<ESpecRefinementMode>(), Arg.Any<CancellationToken>())
      .Returns((SpecRefinement?)null);
    var handler = new GetSpecRefinementDraftQueryHandler(_refinements);

    var dto = await handler.Handle(
      new GetSpecRefinementDraftQuery("RIC-9", ESpecRefinementMode.Business), CancellationToken.None);

    Assert.Null(dto);
  }

  [Fact]
  public async Task GetById_WhenFound_ReturnsDto()
  {
    var spec = NewSpec();
    _refinements.GetByIdAsync(spec.Id, Arg.Any<CancellationToken>()).Returns(spec);
    var handler = new GetSpecRefinementByIdQueryHandler(_refinements);

    var dto = await handler.Handle(new GetSpecRefinementByIdQuery(spec.Id), CancellationToken.None);

    Assert.NotNull(dto);
    Assert.Equal(spec.Id, dto!.Id);
  }

  [Fact]
  public async Task List_MapsAllToDtos()
  {
    _refinements.ListByUserAsync(
      Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<Guid?>(),
      Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SpecRefinement> { NewSpec("RIC-1"), NewSpec("RIC-2") });
    var handler = new ListSpecRefinementsQueryHandler(_refinements, _currentUser);

    var list = await handler.Handle(
      new ListSpecRefinementsQuery(Guid.NewGuid(), 20, null), CancellationToken.None);

    Assert.Equal(2, list.Count);
  }

  [Fact]
  public async Task Save_NewDraft_UpsertsAndReturnsDto()
  {
    var handler = new SaveSpecRefinementCommandHandler(_refinements, _users, _currentUser);
    var conversation = new List<SpecMessageDto> { new("po", "requisito", DateTime.UtcNow) };
    var cmd = new SaveSpecRefinementCommand(
      null, "ric-7", ESpecRefinementMode.Business, conversation, "doc", 80, true, null, Guid.NewGuid());

    var dto = await handler.Handle(cmd, CancellationToken.None);

    await _refinements.Received(1).UpsertAsync(Arg.Any<SpecRefinement>(), Arg.Any<CancellationToken>());
    Assert.Equal("RIC-7", dto.IssueKey);
    Assert.Equal(80, dto.Certainty);
    Assert.True(dto.Ready);
  }

  [Fact]
  public async Task Save_TechnicalMode_SplitsDocuments()
  {
    SpecRefinement? captured = null;
    _refinements.When(r => r.UpsertAsync(Arg.Any<SpecRefinement>(), Arg.Any<CancellationToken>()))
      .Do(ci => captured = ci.Arg<SpecRefinement>());
    var handler = new SaveSpecRefinementCommandHandler(_refinements, _users, _currentUser);
    var artifact = "<!-- arquivo: spec.md -->\nconteudo spec\n<!-- arquivo: plan.md -->\nconteudo plan";
    var cmd = new SaveSpecRefinementCommand(
      null, "RIC-8", ESpecRefinementMode.Technical,
      new List<SpecMessageDto>(), artifact, 90, false, null, Guid.NewGuid());

    await handler.Handle(cmd, CancellationToken.None);

    Assert.NotNull(captured);
    Assert.NotNull(captured!.Documents);
    Assert.Equal("conteudo spec", captured.Documents!.Spec);
    Assert.Equal("conteudo plan", captured.Documents.Plan);
  }
}

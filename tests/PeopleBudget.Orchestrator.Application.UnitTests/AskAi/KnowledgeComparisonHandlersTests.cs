using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Commands.AskAi;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Queries.AskAi;
using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.AskAi;

/// <summary>Comparativo Vetorial x BM25: modo <c>compare</c> do ask, voto e placar.</summary>
public class KnowledgeComparisonHandlersTests
{
  private readonly IRagRetriever _retrieval = Substitute.For<IRagRetriever>();
  private readonly IRagTextSearch _search = Substitute.For<IRagTextSearch>();
  private readonly IRagAnswerGenerator _generator = Substitute.For<IRagAnswerGenerator>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IDatabaseQuestionAnswerer _databaseAnswerer = Substitute.For<IDatabaseQuestionAnswerer>();
  private readonly IKnowledgeQaMessageRepository _messages = Substitute.For<IKnowledgeQaMessageRepository>();
  private readonly IRagRetrievalComparer _comparer = Substitute.For<IRagRetrievalComparer>();
  private readonly Guid _userId = Guid.NewGuid();

  public KnowledgeComparisonHandlersTests()
  {
    _currentUser.UserId.Returns(_userId);
    _generator.GenerateAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), Arg.Any<string>(),
        Arg.Any<CancellationToken>())
      .Returns(ci => "resposta com " + ci.ArgAt<IReadOnlyList<KeywordKnowledgeHit>>(1)[0].Source);
  }

  private AskKnowledgeCommandHandler NewAskHandler()
    => new(_retrieval, _search, _generator, _databaseAnswerer, _currentUser, _projects, _messages,
      NullLogger<AskKnowledgeCommandHandler>.Instance, _comparer);

  private static KeywordKnowledgeHit Hit(string source, double score) => new(source, source, "trecho", "x", score);

  [Fact]
  public async Task Compare_GeraUmaRespostaPorLadoEGravaNoHistorico()
  {
    _comparer.CompareAsync("pergunta", Arg.Any<IReadOnlyCollection<string>?>(), 6, Arg.Any<CancellationToken>())
      .Returns(new RetrievalComparisonResult(
        new RetrievalSideResult("vector", "ok", null, 120, [Hit("docs/a.md", 0.9)]),
        new RetrievalSideResult("bm25", "ok", null, 40, [Hit("docs/b.md", 4.1), Hit("docs/a.md", 3.0)]),
        new RetrievalComparisonMetrics(1, 0.5, 2, null)));

    var response = await NewAskHandler().Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("pergunta", "compare", "details")), CancellationToken.None);

    Assert.Equal("compare", response.Mode);
    Assert.True(response.HasAnswer);
    var comparison = response.Comparison!;
    Assert.Equal("resposta com docs/a.md", comparison.Vector.Answer);
    Assert.Equal("resposta com docs/b.md", comparison.Bm25.Answer);
    Assert.Equal(2, comparison.Bm25.Sources.Count);
    Assert.Equal(0.5, comparison.Metrics.Jaccard);
    await _generator.Received(2).GenerateAsync("pergunta", Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), "details",
      Arg.Any<CancellationToken>());
    await _retrieval.DidNotReceive().SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>());
    await _messages.Received(1).AddAsync(
      Arg.Is<KnowledgeQaMessage>(m => m.Mode == "compare" && m.Comparison != null
        && m.Comparison.Vector.Answer == "resposta com docs/a.md" && m.Comparison.Bm25.Sources.Count == 2),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Compare_LadoIndisponivelNaoGeraResposta()
  {
    _comparer.CompareAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(new RetrievalComparisonResult(
        new RetrievalSideResult("vector", "indisponivel", "Sem chave de embedding", 3, []),
        new RetrievalSideResult("bm25", "ok", null, 40, [Hit("docs/b.md", 4.1)]),
        new RetrievalComparisonMetrics(0, 0, null, null)));

    var response = await NewAskHandler().Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("pergunta", "compare")), CancellationToken.None);

    Assert.Null(response.Comparison!.Vector.Answer);
    Assert.Equal("indisponivel", response.Comparison.Vector.Status);
    Assert.Equal("Sem chave de embedding", response.Comparison.Vector.Reason);
    Assert.NotNull(response.Comparison.Bm25.Answer);
    await _generator.Received(1).GenerateAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), "direct",
      Arg.Any<CancellationToken>());
  }

  private KnowledgeQaMessage CompareMessage(Guid owner)
    => KnowledgeQaMessage.Create(owner, null, "compare", "p", null, true, comparison: KnowledgeQaComparison.Create(
      KnowledgeQaComparisonSide.Create("ok", null, 1, 1, "a", []),
      KnowledgeQaComparisonSide.Create("ok", null, 1, 1, "b", []), 0, 0, null, null));

  [Fact]
  public async Task Vote_DoAutor_GravaESobrescreve()
  {
    var message = CompareMessage(_userId);
    _messages.GetByIdAsync(message.Id, Arg.Any<CancellationToken>()).Returns(message);
    var handler = new VoteKnowledgeComparisonCommandHandler(_messages, _currentUser);

    Assert.Equal(KnowledgeComparisonVoteOutcome.Saved,
      await handler.Handle(new VoteKnowledgeComparisonCommand(message.Id.Value, "vector"), CancellationToken.None));
    Assert.Equal(KnowledgeComparisonVoteOutcome.Saved,
      await handler.Handle(new VoteKnowledgeComparisonCommand(message.Id.Value, "TIE"), CancellationToken.None));

    Assert.Equal("tie", message.Comparison!.Vote);
    await _messages.Received(2).SaveComparisonVoteAsync(message, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Vote_DeOutroUsuarioOuForaDoComparativo_NotFound()
  {
    var alheia = CompareMessage(Guid.NewGuid());
    var semComparativo = KnowledgeQaMessage.Create(_userId, null, "direct", "p", "r", true);
    _messages.GetByIdAsync(alheia.Id, Arg.Any<CancellationToken>()).Returns(alheia);
    _messages.GetByIdAsync(semComparativo.Id, Arg.Any<CancellationToken>()).Returns(semComparativo);
    var handler = new VoteKnowledgeComparisonCommandHandler(_messages, _currentUser);

    Assert.Equal(KnowledgeComparisonVoteOutcome.NotFound,
      await handler.Handle(new VoteKnowledgeComparisonCommand(alheia.Id.Value, "bm25"), CancellationToken.None));
    Assert.Equal(KnowledgeComparisonVoteOutcome.NotFound,
      await handler.Handle(new VoteKnowledgeComparisonCommand(semComparativo.Id.Value, "bm25"), CancellationToken.None));
    await _messages.DidNotReceive().SaveComparisonVoteAsync(Arg.Any<KnowledgeQaMessage>(), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("melhor")]
  [InlineData("")]
  [InlineData(null)]
  public async Task Vote_VencedorInvalido(string? winner)
  {
    var handler = new VoteKnowledgeComparisonCommandHandler(_messages, _currentUser);

    var outcome = await handler.Handle(new VoteKnowledgeComparisonCommand(Guid.NewGuid(), winner), CancellationToken.None);

    Assert.Equal(KnowledgeComparisonVoteOutcome.InvalidWinner, outcome);
  }

  [Fact]
  public async Task Summary_PlacarDoUsuarioEDoProjetoComPercentuais()
  {
    var project = Guid.NewGuid();
    _currentUser.ActiveProjectId.Returns(project);
    _messages.GetComparisonStatsAsync(project, _userId, Arg.Any<CancellationToken>())
      .Returns(new KnowledgeQaComparisonStats(5, 4, 2, 1, 1, 0, 812.4, 95.6));
    _messages.GetComparisonStatsAsync(project, null, Arg.Any<CancellationToken>())
      .Returns(new KnowledgeQaComparisonStats(10, 8, 2, 4, 1, 1, 700, 100));

    var summary = await new GetKnowledgeComparisonSummaryQueryHandler(_messages, _currentUser)
      .Handle(new GetKnowledgeComparisonSummaryQuery(), CancellationToken.None);

    Assert.Equal(50, summary.Mine.VectorWinPct);
    Assert.Equal(25, summary.Mine.Bm25WinPct);
    Assert.Equal(25, summary.Mine.TiePct);
    Assert.Equal(812, summary.Mine.AvgVectorMs);
    Assert.Equal(96, summary.Mine.AvgBm25Ms);
    Assert.Equal(50, summary.Project.Bm25WinPct);
    Assert.Equal(12.5, summary.Project.NonePct);
  }
}

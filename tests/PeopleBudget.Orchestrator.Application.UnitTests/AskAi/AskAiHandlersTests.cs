using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Application.Commands.AskAi;
using PeopleBudget.Orchestrator.Application.Commands.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.AskAi;

// Cobre os handlers da area Knowledge: Q&A ("Pergunte para IA") e os dois
// reindexadores (codigo/documentos). Servicos externos (busca por palavra-chave,
// gerador de resposta e indexadores) sao mockados com NSubstitute; o teste
// verifica a orquestracao (chamadas + mapeamento).
public class KnowledgeHandlersTests
{
  private readonly IRagRetriever _retrieval = Substitute.For<IRagRetriever>();
  private readonly IRagTextSearch _search = Substitute.For<IRagTextSearch>();
  private readonly IRagAnswerGenerator _generator = Substitute.For<IRagAnswerGenerator>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IDatabaseQuestionAnswerer _databaseAnswerer = Substitute.For<IDatabaseQuestionAnswerer>();

  public KnowledgeHandlersTests()
  {
    // Pipeline oficial (retrieval) vazio por padrao -> exercita o fallback por
    // palavra-chave (_search), que e o que as assercoes de fonte/score verificam.
    _retrieval.SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>())
      .Returns(new List<KnowledgeSearchResult>());
  }

  private readonly IKnowledgeQaMessageRepository _messages = Substitute.For<IKnowledgeQaMessageRepository>();

  private AskKnowledgeCommandHandler NewAskHandler()
    => new(_retrieval, _search, _generator, _databaseAnswerer, _currentUser, _projects, _messages,
      NullLogger<AskKnowledgeCommandHandler>.Instance);

  [Theory]
  [InlineData(ELlmChannel.ApiKey, "ApiKey")]
  [InlineData(ELlmChannel.Cli, "Cli")]
  public async Task Ask_ReportsAndPersistsTheActualGenerationChannel(ELlmChannel channel, string expected)
  {
    _currentUser.UserId.Returns(Guid.NewGuid());
    _databaseAnswerer.AnswerAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new DatabaseAnswer(true, "19", [], 100));
    var completion = Substitute.For<IPromptCompletion>();
    completion.UsedChannels.Returns(new[] { channel });
    var handler = new AskKnowledgeCommandHandler(_retrieval, _search, _generator, _databaseAnswerer,
      _currentUser, _projects, _messages, NullLogger<AskKnowledgeCommandHandler>.Instance, completion: completion);

    var response = await handler.Handle(new AskKnowledgeCommand(new AskKnowledgeRequest("quantas empresas?", "database")), CancellationToken.None);

    Assert.Equal(expected, response.GenerationChannel);
    await _messages.Received(1).AddAsync(Arg.Is<KnowledgeQaMessage>(m => m.GenerationChannel == expected), Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-229: toda troca vira historico do usuario. Gravar depois de
  /// responder, e nao antes, para o registro carregar a resposta real.</summary>
  [Fact]
  public async Task Ask_PersistsTheExchangeForTheCurrentUser()
  {
    _currentUser.UserId.Returns(Guid.NewGuid());
    _databaseAnswerer.AnswerAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new DatabaseAnswer(true, "**19**", [], 100));

    await NewAskHandler().Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("quantas empresas?", "database")),
      CancellationToken.None);

    await _messages.Received(1).AddAsync(
      Arg.Is<KnowledgeQaMessage>(m => m.Question == "quantas empresas?" && m.Mode == "database" && m.HasAnswer),
      Arg.Any<CancellationToken>());
  }

  /// <summary>Falha ao gravar o historico nao pode derrubar a resposta: o usuario ja
  /// esperou a geracao inteira.</summary>
  [Fact]
  public async Task Ask_WhenHistoryWriteFails_StillReturnsTheAnswer()
  {
    _currentUser.UserId.Returns(Guid.NewGuid());
    _databaseAnswerer.AnswerAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new DatabaseAnswer(true, "**19**", [], 100));
    _messages.AddAsync(Arg.Any<KnowledgeQaMessage>(), Arg.Any<CancellationToken>())
      .Returns<Task>(_ => throw new InvalidOperationException("mongo fora"));

    var response = await NewAskHandler().Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("quantas empresas?", "database")),
      CancellationToken.None);

    Assert.True(response.HasAnswer);
    Assert.Equal("**19**", response.Answer);
    Assert.Null(response.Id);
  }

  /// <summary>RIC-229: o modo `database` troca a ORIGEM da resposta. Nao passa por
  /// retrieval documental, nao cita fonte, e devolve as consultas executadas para a
  /// tela poder oferecer o "Veja a consulta".</summary>
  [Fact]
  public async Task Ask_DatabaseMode_BypassesRetrievalAndReturnsExecutedQueries()
  {
    _databaseAnswerer.AnswerAsync("quantas empresas ativas?", Arg.Any<CancellationToken>())
      .Returns(new DatabaseAnswer(
        true,
        "**19**",
        new List<DatabaseAnswerQuery>
        {
          new("tenant0159", "Employer", "count", "{\"Active\":true}",
            "db.Employer.countDocuments({\"Active\":true})", "19")
        },
        100));

    var response = await NewAskHandler().Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("quantas empresas ativas?", "database")),
      CancellationToken.None);

    Assert.True(response.HasAnswer);
    Assert.Equal("database", response.Mode);
    Assert.Empty(response.Sources);
    var query = Assert.Single(response.Queries!);
    Assert.Equal("db.Employer.countDocuments({\"Active\":true})", query.MongoShell);
    await _retrieval.DidNotReceive().SearchAsync(
      Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Ask_DatabaseMode_WhenAgentIsAsking_HasNoAnswerAndNoQueries()
  {
    _databaseAnswerer.AnswerAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(new DatabaseAnswer(false, "1. Gerencial ou de planejamento?", [], 60));

    var response = await NewAskHandler().Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("quantas simulacoes?", "database")),
      CancellationToken.None);

    Assert.False(response.HasAnswer);
    Assert.Contains("Gerencial ou de planejamento", response.Answer);
    Assert.Empty(response.Queries!);
  }

  private static IReadOnlyList<KeywordKnowledgeHit> OneHit() => new List<KeywordKnowledgeHit>
  {
    new("Titulo", "fonte.md", "trecho", "Documentation", 0.9)
  };

  [Fact]
  public async Task Ask_BlankQuestion_ReturnsNoAnswerWithDefaultStyle()
  {
    var handler = NewAskHandler();

    var res = await handler.Handle(new AskKnowledgeCommand(new AskKnowledgeRequest("   ")), CancellationToken.None);

    Assert.False(res.HasAnswer);
    Assert.Null(res.Answer);
    Assert.Empty(res.Sources);
    Assert.Equal("direct", res.Mode);
    await _search.DidNotReceive().SearchAsync(
      Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Ask_BlankQuestion_KeepsValidStyleFromMode()
  {
    var handler = NewAskHandler();

    // Estilo valido e normalizado (trim + lower) mesmo sem pergunta.
    var res = await handler.Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("", "  Guide ")), CancellationToken.None);

    Assert.False(res.HasAnswer);
    Assert.Equal("guide", res.Mode);
  }

  [Fact]
  public async Task Ask_NoHits_ReturnsNoAnswerAndSkipsGeneration()
  {
    _search.SearchAsync(Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(new List<KeywordKnowledgeHit>());
    var handler = NewAskHandler();

    var res = await handler.Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("pergunta")), CancellationToken.None);

    Assert.False(res.HasAnswer);
    Assert.Empty(res.Sources);
    await _generator.DidNotReceive().GenerateAsync(
      Arg.Any<string>(), Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Ask_WithHits_GeneratesAnswerAndMapsSources()
  {
    _search.SearchAsync(Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(OneHit());
    _generator.GenerateAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns("resposta gerada");
    var handler = NewAskHandler();

    var res = await handler.Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("pergunta", "details")), CancellationToken.None);

    Assert.True(res.HasAnswer);
    Assert.Equal("resposta gerada", res.Answer);
    Assert.Equal("details", res.Mode);
    var src = Assert.Single(res.Sources);
    Assert.Equal("Titulo", src.Title);
    Assert.Equal("fonte.md", src.Source);
    Assert.Equal("trecho", src.Snippet);
    Assert.Equal("Documentation", src.Lane);
    Assert.Equal(0.9, src.Score);
    // Retrieval busca em TODAS as lanes (mode null) com TopK=6.
    await _search.Received(1).SearchAsync("pergunta", null, 6, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Ask_ScopesRetrievalToActiveProjectAndUser()
  {
    var projectId = Guid.NewGuid();
    _currentUser.ActiveProjectId.Returns(projectId);
    _currentUser.Email.Returns("po@totvs.com.br");
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
      .Returns(ProjectAggregate.Create("HR PeopleBudget", "hr-peoplebudget", "desc", Guid.NewGuid()));
    _search.SearchAsync(Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(OneHit());
    _generator.GenerateAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns("ok");
    var handler = NewAskHandler();

    await handler.Handle(new AskKnowledgeCommand(new AskKnowledgeRequest("pergunta")), CancellationToken.None);

    await _retrieval.Received(1).SearchAsync(
      Arg.Is<KnowledgeSearchRequest>(r =>
        r.Projects.Count == 1 && r.Projects.Contains("hr-peoplebudget") &&
        r.UserIdOrEmail == "po@totvs.com.br"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Ask_NoActiveProject_UsesEmptyScope()
  {
    _currentUser.ActiveProjectId.Returns((Guid?)null);
    _search.SearchAsync(Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(OneHit());
    _generator.GenerateAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns("ok");
    var handler = NewAskHandler();

    await handler.Handle(new AskKnowledgeCommand(new AskKnowledgeRequest("pergunta")), CancellationToken.None);

    await _retrieval.Received(1).SearchAsync(
      Arg.Is<KnowledgeSearchRequest>(r => r.Projects.Count == 0),
      Arg.Any<CancellationToken>());
    await _projects.DidNotReceive().GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Ask_InvalidMode_FallsBackToDirect()
  {
    _search.SearchAsync(Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(OneHit());
    _generator.GenerateAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<KeywordKnowledgeHit>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns("ok");
    var handler = NewAskHandler();

    var res = await handler.Handle(
      new AskKnowledgeCommand(new AskKnowledgeRequest("q", "modo-invalido")), CancellationToken.None);

    Assert.Equal("direct", res.Mode);
  }

  [Fact]
  public async Task ReindexDocument_MapsRequestAndResult()
  {
    var indexer = Substitute.For<IRagDocumentIndexer>();
    indexer.IndexAsync(Arg.Any<DocumentKnowledgeIndexRequest>(), Arg.Any<CancellationToken>())
      .Returns(new DocumentKnowledgeIndexResult(3, 20, 80, new List<string> { "faq" }, new List<string>()));
    var handler = new ReindexDocumentKnowledgeCommandHandler(indexer);
    var req = new ReindexDocumentKnowledgeRequest(new List<string> { "faq" }, ForceFullReindex: false);

    var res = await handler.Handle(new ReindexDocumentKnowledgeCommand(req), CancellationToken.None);

    Assert.Equal(3, res.SourcesIndexed);
    Assert.Equal(20, res.FilesIndexed);
    Assert.Equal(80, res.ChunksIndexed);
    Assert.Equal(new List<string> { "faq" }, res.IndexedCategories);
    Assert.Empty(res.Warnings);
    await indexer.Received(1).IndexAsync(
      Arg.Is<DocumentKnowledgeIndexRequest>(r => !r.ForceFullReindex && r.Categories!.Count == 1),
      Arg.Any<CancellationToken>());
  }
}

using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.AskAi;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.AskAi;

/// <summary>
/// RIC-229, modo Base de dados. A garantia central: **o numero nunca vem da LLM**.
/// Ela declara a intencao de consulta, o backend executa e formata. O que o teste
/// protege e essa fronteira — se alguem fizer a resposta usar texto do modelo, o
/// "nunca inventar numero" volta a ser so uma instrucao de prompt.
/// </summary>
public class CliDatabaseQuestionAnswererTests
{
  private const string DevTenant = "tenant0159a3f6aec1457ca9700341d88ce49a";

  private readonly IRagTextSearch _search = Substitute.For<IRagTextSearch>();
  private readonly IPromptTemplateRepository _templates = Substitute.For<IPromptTemplateRepository>();
  private readonly IPromptCompletion _completion = Substitute.For<IPromptCompletion>();
  private readonly IProductDatabaseReadService _productRead = Substitute.For<IProductDatabaseReadService>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public CliDatabaseQuestionAnswererTests()
  {
    _templates.GetByNameAsync("ask-ai/prompt/database", Arg.Any<CancellationToken>())
      .Returns(PromptTemplate.Create("ask-ai/prompt/database", "{{QUESTION}}|{{CONTEXT}}", Guid.NewGuid()));

    _search.SearchAsync(Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(new List<KeywordKnowledgeHit>
      {
        new("dicionario", "docs/peoplebudget/database/04-dicionario-de-termos.md", "empresa = Employer", "Documentacao", 0.9)
      });

    _productRead.DefaultDatabase.Returns(DevTenant);
  }

  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  private readonly IScriptValidationService _validation = Substitute.For<IScriptValidationService>();

  private CliDatabaseQuestionAnswerer Sut()
    => new(_search, _templates, _completion, _productRead, _validation, _currentUser, _users,
      Substitute.For<ILogger<CliDatabaseQuestionAnswerer>>());

  private void ValidationReturns(QueryValidationResult result)
    => _validation.ValidateAsync(Arg.Any<QueryValidationRequest>(), Arg.Any<CancellationToken>())
      .Returns(result);

  private void LlmReturns(string output)
    => _completion.CompleteAsync(
        "knowledge-database", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
        Arg.Any<CancellationToken>(), Arg.Any<bool>())
      .Returns(new PromptCompletionResult(ELlmChannel.Cli, output));

  [Fact]
  public async Task WhenIntentIsPresent_ExecutesTheQueryAndUsesTheDatabaseNumber()
  {
    LlmReturns("""
      [MENSAGEM]Empregadores ativos.[/MENSAGEM]
      [CONSULTA]{"collection":"Employer","operation":"count","filterJson":"{\"Active\":true}"}[/CONSULTA]
      [CERTEZA]100[/CERTEZA]
      [RESPONDIDO]true[/RESPONDIDO]
      """);
    _productRead.CountAsync("Employer", null, "{\"Active\":true}", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseCountResult(
        "Employer", 19, new ProductDatabaseQuery(DevTenant, "count", "Employer", "{\"Active\":true}")));

    var answer = await Sut().AnswerAsync("quantas empresas ativas?");

    Assert.True(answer.Answered);
    Assert.Contains("**19**", answer.Message);
    Assert.Contains("Empregadores ativos.", answer.Message);
    Assert.Equal(100, answer.Certainty);

    var query = Assert.Single(answer.Queries);
    Assert.Equal("Employer", query.Collection);
    Assert.Equal(DevTenant, query.Database);
    Assert.Equal("db.Employer.countDocuments({\"Active\":true})", query.MongoShell);
  }

  /// <summary>Se a LLM escrever um numero na mensagem, ele NAO pode virar a resposta.
  /// O valor exibido tem que ser o do banco.</summary>
  [Fact]
  public async Task WhenLlmWritesItsOwnNumber_TheDatabaseNumberStillWins()
  {
    LlmReturns("""
      [MENSAGEM]Sao 999 empregadores.[/MENSAGEM]
      [CONSULTA]{"collection":"Employer","operation":"count","filterJson":"{\"Active\":true}"}[/CONSULTA]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead.CountAsync(
        Arg.Is("Employer"), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseCountResult(
        "Employer", 19, new ProductDatabaseQuery(DevTenant, "count", "Employer", "{\"Active\":true}")));

    var answer = await Sut().AnswerAsync("quantas empresas?");

    Assert.StartsWith("**19**", answer.Message);
    Assert.DoesNotContain("999", answer.Message.Split("\n\n")[0]);
  }

  [Fact]
  public async Task WhenIntentIsEmpty_ReturnsTheQuestionsAndDoesNotTouchTheDatabase()
  {
    LlmReturns("""
      [MENSAGEM]1. Simulacao gerencial ou de planejamento?[/MENSAGEM]
      [CONSULTA][/CONSULTA]
      [CERTEZA]60[/CERTEZA]
      [RESPONDIDO]false[/RESPONDIDO]
      """);

    var answer = await Sut().AnswerAsync("quantas simulacoes?");

    Assert.False(answer.Answered);
    Assert.Contains("gerencial ou de planejamento", answer.Message);
    Assert.Empty(answer.Queries);
    Assert.Equal(60, answer.Certainty);
    await _productRead.DidNotReceive().CountAsync(
      Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task WhenQueryFails_ReturnsTheAttemptedQueryInsteadOfThrowing()
  {
    LlmReturns("""
      [MENSAGEM]ok[/MENSAGEM]
      [CONSULTA]{"collection":"NaoExiste","operation":"count"}[/CONSULTA]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead.CountAsync("NaoExiste", null, null, Arg.Any<CancellationToken>())
      .Returns<ProductDatabaseCountResult>(_ => throw new InvalidOperationException("colecao invalida"));

    var answer = await Sut().AnswerAsync("quantos nao existe?");

    Assert.False(answer.Answered);
    Assert.Contains("colecao invalida", answer.Message);
    var query = Assert.Single(answer.Queries);
    Assert.Equal("erro", query.Outcome);
  }

  /// <summary>Quem pede "liste as ultimas simulacoes com nome e status" quer VER as
  /// linhas. Responder "10 documento(s)" e tecnicamente verdadeiro e inutil.</summary>
  [Fact]
  public async Task Find_RendersTheDocumentsAsATable_NotJustTheCount()
  {
    LlmReturns("""
      [MENSAGEM]Ultimas simulacoes de planejamento.[/MENSAGEM]
      [CONSULTA]{"collection":"SimulationPlanning","operation":"find","limit":2}[/CONSULTA]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead
      .FindAsync(Arg.Is("SimulationPlanning"), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseFindResult(
        "SimulationPlanning",
        new List<string> { "{ }", "{ }" },
        new ProductDatabaseQuery(DevTenant, "find", "SimulationPlanning", null, null, null, 2),
        new List<IReadOnlyDictionary<string, string>>
        {
          new Dictionary<string, string> { ["Name"] = "Cenario A", ["Status"] = "Executed" },
          new Dictionary<string, string> { ["Name"] = "Cenario B", ["Status"] = "Draft" },
        }));

    var answer = await Sut().AnswerAsync("liste as ultimas simulacoes");

    Assert.True(answer.Answered);
    Assert.Contains("| Name | Status |", answer.Message);
    Assert.Contains("| Cenario A | Executed |", answer.Message);
    Assert.Contains("| Cenario B | Draft |", answer.Message);
    Assert.Contains("Ultimas simulacoes de planejamento.", answer.Message);
  }

  /// <summary>RIC-229: o usuario pediu o NOME do status e o agente respondeu que nao
  /// tinha acesso ao enum — o arquivo estava no disco dele. Agora o agente devolve o
  /// mapa que leu do codigo e o BACKEND aplica sobre o valor que veio do banco: o
  /// numero continua nascendo do Mongo, so o rotulo vem do modelo.</summary>
  [Fact]
  public async Task Find_AppliesTheEnumTranslationSuppliedByTheAgent()
  {
    LlmReturns("""
      [MENSAGEM]Ultimas simulacoes.[/MENSAGEM]
      [CONSULTA]{"collection":"SimulationPlanning","operation":"find","limit":2}[/CONSULTA]
      [TRADUCAO]{"Status":{"0":"InDraft","3":"Error"}}[/TRADUCAO]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead
      .FindAsync(Arg.Is("SimulationPlanning"), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseFindResult(
        "SimulationPlanning",
        new List<string> { "{ }", "{ }" },
        new ProductDatabaseQuery(DevTenant, "find", "SimulationPlanning", null, null, null, 2),
        new List<IReadOnlyDictionary<string, string>>
        {
          new Dictionary<string, string> { ["Name"] = "Cenario A", ["Status"] = "0" },
          new Dictionary<string, string> { ["Name"] = "Cenario B", ["Status"] = "3" },
        }));

    var answer = await Sut().AnswerAsync("liste as simulacoes com o nome do status");

    Assert.Contains("| Cenario A | InDraft |", answer.Message);
    Assert.Contains("| Cenario B | Error |", answer.Message);
  }

  /// <summary>Valor fora do mapa passa intacto: melhor mostrar o numero cru do que
  /// inventar um rotulo que nao existe no enum.</summary>
  [Fact]
  public async Task Find_LeavesUntranslatedValuesAsTheyAre()
  {
    LlmReturns("""
      [MENSAGEM]ok[/MENSAGEM]
      [CONSULTA]{"collection":"SimulationPlanning","operation":"find"}[/CONSULTA]
      [TRADUCAO]{"Status":{"0":"InDraft"}}[/TRADUCAO]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead
      .FindAsync(Arg.Is("SimulationPlanning"), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseFindResult(
        "SimulationPlanning",
        new List<string> { "{ }" },
        new ProductDatabaseQuery(DevTenant, "find", "SimulationPlanning"),
        new List<IReadOnlyDictionary<string, string>>
        {
          new Dictionary<string, string> { ["Status"] = "99" },
        }));

    var answer = await Sut().AnswerAsync("liste");

    Assert.Contains("| 99 |", answer.Message);
  }

  [Fact]
  public async Task Find_WithNoDocuments_SaysNothingWasFound()
  {
    LlmReturns("""
      [MENSAGEM][/MENSAGEM]
      [CONSULTA]{"collection":"Employer","operation":"find"}[/CONSULTA]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead
      .FindAsync(Arg.Is("Employer"), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseFindResult(
        "Employer",
        new List<string>(),
        new ProductDatabaseQuery(DevTenant, "find", "Employer"),
        new List<IReadOnlyDictionary<string, string>>()));

    var answer = await Sut().AnswerAsync("liste os empregadores");

    Assert.Contains("Nenhum documento encontrado", answer.Message);
  }

  [Fact]
  public async Task WhenTemplateIsMissing_SaysSoInsteadOfGuessing()
  {
    _templates.GetByNameAsync("ask-ai/prompt/database", Arg.Any<CancellationToken>())
      .Returns((PromptTemplate?)null);

    var answer = await Sut().AnswerAsync("quantas empresas?");

    Assert.False(answer.Answered);
    Assert.Equal(CliDatabaseQuestionAnswerer.MsgTemplateMissing, answer.Message);
  }

  [Fact]
  public async Task WhenLlmReturnsNothing_SaysSo()
  {
    LlmReturns(string.Empty);

    var answer = await Sut().AnswerAsync("quantas empresas?");

    Assert.False(answer.Answered);
    Assert.Equal(CliDatabaseQuestionAnswerer.MsgNoOutput, answer.Message);
  }
}

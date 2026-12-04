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
/// A rota de script do modo Base de dados (RIC-229).
///
/// O que estes testes protegem: a resposta consultiva deixou de ser tratada como
/// falha, mas NAO virou passe livre. Um script so chega ao usuario depois de passar
/// pela conferencia de forma (tem dry-run? a escrita esta comentada?) e pela
/// conferencia de conteudo (a query roda? quantos documentos ela alcanca?).
/// </summary>
public class DatabaseModeScriptRouteTests
{
  private const string DevTenant = "tenant0159a3f6aec1457ca9700341d88ce49a";

  private const string ValidScript = """
// PASSO 1 - DRY-RUN
db.Employer.countDocuments({ Active: true })
// PASSO 3 - EXECUCAO
// db.Employer.updateMany({ Active: true }, { $set: { Active: false } })
""";

  private readonly IRagTextSearch _search = Substitute.For<IRagTextSearch>();
  private readonly IPromptTemplateRepository _templates = Substitute.For<IPromptTemplateRepository>();
  private readonly IPromptCompletion _completion = Substitute.For<IPromptCompletion>();
  private readonly IProductDatabaseReadService _productRead = Substitute.For<IProductDatabaseReadService>();
  private readonly IScriptValidationService _validation = Substitute.For<IScriptValidationService>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  public DatabaseModeScriptRouteTests()
  {
    _templates.GetByNameAsync("ask-ai/prompt/database", Arg.Any<CancellationToken>())
      .Returns(PromptTemplate.Create("ask-ai/prompt/database", "{{QUESTION}}|{{CONTEXT}}", Guid.NewGuid()));

    _search.SearchAsync(Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(new List<KeywordKnowledgeHit>());

    _productRead.DefaultDatabase.Returns(DevTenant);
  }

  private CliDatabaseQuestionAnswerer Sut()
    => new(_search, _templates, _completion, _productRead, _validation, _currentUser, _users,
      Substitute.For<ILogger<CliDatabaseQuestionAnswerer>>());

  private void LlmReturns(string output)
    => _completion.CompleteAsync(
        "knowledge-database", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
        Arg.Any<CancellationToken>(), Arg.Any<bool>())
      .Returns(new PromptCompletionResult(ELlmChannel.Cli, output));

  private void ValidationReturns(QueryValidationResult result)
    => _validation.ValidateAsync(Arg.Any<QueryValidationRequest>(), Arg.Any<CancellationToken>())
      .Returns(result);

  private static string Response(string kind, string script, string consulta =
    """{"collection":"Employer","operation":"update","filterJson":"{\"Active\":true}"}""")
    => $"""
      [TIPO]{kind}[/TIPO]
      [MENSAGEM]Desativa empregadores sem CNPJ.[/MENSAGEM]
      [CONSULTA]{consulta}[/CONSULTA]
      [SCRIPT]{script}[/SCRIPT]
      [CERTEZA]100[/CERTEZA]
      [RESPONDIDO]true[/RESPONDIDO]
      """;

  [Fact]
  public async Task ScriptValidado_ShouldEntregarComAContagemDeAfetados()
  {
    LlmReturns(Response("SCRIPT", ValidScript));
    ValidationReturns(new QueryValidationResult(EQueryOperation.Update, Passed: true, AffectedCount: 1247));

    var answer = await Sut().AnswerAsync("monta o update para desativar empregadores sem CNPJ");

    Assert.True(answer.Answered);
    Assert.Equal(EDatabaseAnswerKind.Script, answer.Kind);
    Assert.Equal(ValidScript, answer.Script);
    Assert.Contains("1247", answer.Message);
    Assert.Contains("alterados", answer.Message);
  }

  /// <summary>Era o buraco central: sem bloco CONSULTA, qualquer resposta virava
  /// "nao consegui identificar qual consulta responde". Na rota de script isso nao
  /// pode mais acontecer.</summary>
  [Fact]
  public async Task RotaDeScript_ShouldNaoCairEmMsgNoIntent()
  {
    LlmReturns(Response("EXTRACAO", "db.Employer.find({ Active: true }).limit(10)"));
    ValidationReturns(new QueryValidationResult(EQueryOperation.Find, Passed: true, AffectedCount: 10));

    var answer = await Sut().AnswerAsync("monta a extracao de empregadores");

    Assert.True(answer.Answered);
    Assert.Equal(EDatabaseAnswerKind.Extraction, answer.Kind);
    Assert.DoesNotContain(CliDatabaseQuestionAnswerer.MsgNoIntent, answer.Message);
  }

  /// <summary>
  /// Escopo reduzido em 08/08: so a EXCLUSAO descomentada recusa o script. Update e insert
  /// passam — o script e material de trabalho, e travar escrita atrapalhava mais do que
  /// protegia. Delete fisico continua exigindo descomentar de proposito, por ser irreversivel.
  /// </summary>
  [Fact]
  public async Task ScriptComExclusaoDescomentada_ShouldSerRecusado()
  {
    LlmReturns(Response("SCRIPT", """
db.Employer.find({ Active: true }).limit(10)
db.Employer.deleteMany({ Active: false })
"""));

    var answer = await Sut().AnswerAsync("monta a exclusao");

    Assert.False(answer.Answered);
    Assert.Null(answer.Script);
    Assert.Contains("EXCLUSAO", answer.Message);
    await _validation.DidNotReceive().ValidateAsync(
      Arg.Any<QueryValidationRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ScriptSemDryRun_ShouldSerRecusado()
  {
    LlmReturns(Response("SCRIPT", "// db.Employer.updateMany({}, { $set: { Active: false } })"));

    var answer = await Sut().AnswerAsync("monta o update");

    Assert.False(answer.Answered);
    Assert.Contains("dry-run", answer.Message);
  }

  /// <summary>Recusa de exclusao vem com o caminho certo junto. Sem isso o usuario
  /// escreve o deleteMany na mao, que e o desfecho que a proibicao queria evitar.</summary>
  [Fact]
  public async Task OperacaoRecusada_ShouldMostrarAAlternativa()
  {
    LlmReturns(Response("SCRIPT", ValidScript));
    ValidationReturns(new QueryValidationResult(
      EQueryOperation.Find,
      Passed: false,
      RejectionReason: "Exclusao de documento nao e gerada por este modulo.",
      Alternative: "Use update de 'Active' para false."));

    var answer = await Sut().AnswerAsync("apaga as simulacoes canceladas");

    Assert.False(answer.Answered);
    Assert.Null(answer.Script);
    Assert.Contains("Active", answer.Message);
  }

  [Fact]
  public async Task ScriptSemConsultaDeConferencia_ShouldSerRecusado()
  {
    LlmReturns(Response("SCRIPT", ValidScript, consulta: string.Empty));

    var answer = await Sut().AnswerAsync("monta o update");

    Assert.False(answer.Answered);
    Assert.Contains("validar", answer.Message);
  }

  /// <summary>Compatibilidade: resposta sem TIPO e o prompt antigo. Tem que continuar
  /// caindo na rota de dado, nao num estado novo.</summary>
  [Fact]
  public async Task RespostaSemTipo_ShouldSeguirComoConsulta()
  {
    LlmReturns("""
      [MENSAGEM]Empregadores ativos.[/MENSAGEM]
      [CONSULTA]{"collection":"Employer","operation":"count","filterJson":"{\"Active\":true}"}[/CONSULTA]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead.CountAsync("Employer", null, "{\"Active\":true}", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseCountResult(
        "Employer", 19, new ProductDatabaseQuery(DevTenant, "count", "Employer", "{\"Active\":true}")));

    var answer = await Sut().AnswerAsync("quantas empresas ativas?");

    Assert.Equal(EDatabaseAnswerKind.Query, answer.Kind);
    Assert.Contains("**19**", answer.Message);
    Assert.Null(answer.Script);
  }

  [Fact]
  public async Task TipoDesconhecido_ShouldSeguirComoConsulta()
  {
    LlmReturns("""
      [TIPO]QUALQUER_COISA[/TIPO]
      [MENSAGEM]x[/MENSAGEM]
      [CONSULTA]{"collection":"Employer","operation":"count"}[/CONSULTA]
      [CERTEZA]100[/CERTEZA]
      """);
    _productRead.CountAsync("Employer", null, null, Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseCountResult(
        "Employer", 21, new ProductDatabaseQuery(DevTenant, "count", "Employer")));

    var answer = await Sut().AnswerAsync("quantas empresas?");

    Assert.Equal(EDatabaseAnswerKind.Query, answer.Kind);
  }
}

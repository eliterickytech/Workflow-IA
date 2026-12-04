using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// CliAnswerGenerator monta o prompt (fallback embutido sem templates no disco) e
/// delega a geracao a IPromptCompletion (LLM default, roteada por canal). Cobre a
/// limpeza de ANSI/hook markers e os ramos de saida (sucesso, vazio/None -> mensagem).
/// </summary>
public class CliAnswerGeneratorTests
{
  private static readonly string Esc = ((char)27).ToString();

  private readonly IPromptCompletion _completion = Substitute.For<IPromptCompletion>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IRagSourceProvider _folders = Substitute.For<IRagSourceProvider>();
  private readonly IPromptTemplateRepository _templates = Substitute.For<IPromptTemplateRepository>();
  private readonly IConfiguration _config = Substitute.For<IConfiguration>();
  private readonly ILogger<CliAnswerGenerator> _logger = Substitute.For<ILogger<CliAnswerGenerator>>();

  private CliAnswerGenerator Sut() => new(_completion, _currentUser, _folders, _templates, _config, _logger);

  private void SetupCompletion(string? output, ELlmChannel channel = ELlmChannel.Cli)
    => _completion.CompleteAsync(
        "knowledge-qa", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new PromptCompletionResult(channel, output));

  private static IReadOnlyList<KeywordKnowledgeHit> Context()
    => new List<KeywordKnowledgeHit> { new("Titulo", "src/a.md", "trecho", "Documentacao", 0.9) };

  [Fact]
  public async Task GenerateAsync_CleansAnsiAndReturnsOutput()
  {
    SetupCompletion("  " + Esc + "[31mResposta" + Esc + "[0m limpa  ");

    var result = await Sut().GenerateAsync("pergunta?", Context(), "direct");

    Assert.Equal("Resposta limpa", result);
  }

  [Fact]
  public async Task GenerateAsync_TruncatesAtHookMarker()
  {
    SetupCompletion("Resposta boa\nStop hook feedback:\nlixo");

    var result = await Sut().GenerateAsync("q", Context(), "details");

    Assert.Equal("Resposta boa", result);
  }

  [Fact]
  public async Task GenerateAsync_WhenOutputEmptyOnUsableChannel_ReturnsEmptyMessage()
  {
    SetupCompletion("   ");

    var result = await Sut().GenerateAsync("q", new List<KeywordKnowledgeHit>(), "guide");

    Assert.Equal(CliAnswerGenerator.MsgEmpty, result);
  }

  [Fact]
  public async Task GenerateAsync_WhenChannelNone_ReturnsNotReadyMessage()
  {
    SetupCompletion(null, ELlmChannel.None);

    var result = await Sut().GenerateAsync("q", Context(), "direct");

    Assert.Equal(CliAnswerGenerator.MsgNotReady, result);
  }

  [Fact]
  public async Task GenerateAsync_ReplacesDoubleQuotesInPromptArgument()
  {
    string? capturedPrompt = null;
    _completion.CompleteAsync(
        "knowledge-qa", Arg.Any<string>(), Arg.Do<string>(p => capturedPrompt = p),
        Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new PromptCompletionResult(ELlmChannel.Cli, "ok"));

    await Sut().GenerateAsync("tem \"aspas\" aqui", Context(), "direct");

    Assert.NotNull(capturedPrompt);
    Assert.DoesNotContain('"', capturedPrompt!);
  }

  [Fact]
  public async Task GenerateAsync_ExtractsHtmlSectionsAndDropsTerminalChrome()
  {
    SetupCompletion(
      "Vou pesquisar as pastas...\n"
      + "<section class='qa-sec'><p>Resposta</p></section>\n"
      + "<section class='qa-sec qa-fontes'><h2 class='qa-title'>Fontes</h2></section>\n"
      + "Changes +0 -0\nAI Credits 38.8\nResume copilot --resume=abc");

    var result = await Sut().GenerateAsync("q", Context(), "direct");

    Assert.StartsWith("<section", result);
    Assert.EndsWith("</section>", result);
    Assert.Contains("qa-fontes", result);
    Assert.DoesNotContain("Vou pesquisar", result);
    Assert.DoesNotContain("AI Credits", result);
  }

  [Fact]
  public async Task GenerateAsync_InjectsActiveProjectKnowledgeFoldersIntoPrompt()
  {
    string? capturedPrompt = null;
    _folders.GetActiveProjectFoldersAsync(Arg.Any<CancellationToken>())
      .Returns(new[] { ".ai/hr-peoplebudget/stack/business-rules", "data/hr-peoplebudget/memory" });
    _completion.CompleteAsync(
        "knowledge-qa", Arg.Any<string>(), Arg.Do<string>(p => capturedPrompt = p),
        Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new PromptCompletionResult(ELlmChannel.Cli, "ok"));

    await Sut().GenerateAsync("o que e premissa?", Context(), "direct");

    Assert.NotNull(capturedPrompt);
    Assert.Contains(".ai/hr-peoplebudget/stack/business-rules", capturedPrompt!);
    Assert.Contains("data/hr-peoplebudget/memory", capturedPrompt!);
    Assert.StartsWith("CONTEXTO DA CONSULTA DO PORTAL", capturedPrompt!);
    Assert.Contains("nao pergunte pelo harness", capturedPrompt!);
    Assert.Contains("somente leitura", capturedPrompt!);
  }
}

using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Infrastructure.SpecAssistant;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.SpecAssistant;

/// <summary>
/// O parser exigia a tag de fechamento de cada secao. Quando o modelo emitia
/// <c>[MENSAGEM]</c> e emendava direto em <c>[ARTEFATO]</c> — sem fechar — a secao vinha
/// nula e o fallback jogava a SAIDA INTEIRA na mensagem, com os quatro documentos SDD
/// dentro. O front anexava isso a conversa e o SDD passava a ser reenviado em todo turno,
/// ate estourar o limite da linha de comando (RIC-121, causa do sintoma da RIC-120).
/// </summary>
public class SpecRefinerParseTests
{
  [Fact]
  public async Task TurnoSomenteComPerguntas_PreservaDocumentoAtual()
  {
    var root = Path.Combine(Path.GetTempPath(), "pb-refiner-" + Guid.NewGuid().ToString("N"));
    var templates = Path.Combine(root, ".ai", "_shared", "templates", "spec-assistant", "prompt");
    Directory.CreateDirectory(templates);
    await File.WriteAllTextAsync(Path.Combine(templates, "tecnico.md"), "{{ARTEFATO_ATUAL}}");
    try
    {
      var completion = Substitute.For<IPromptCompletion>();
      completion.CompleteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<PromptTurn>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>())
        .Returns(new PromptCompletionResult(ELlmChannel.None, "[MENSAGEM]Qual o resultado esperado?[/MENSAGEM][ARTEFATO][/ARTEFATO][CERTEZA]80[/CERTEZA][PRONTO]false[/PRONTO]"));
      var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Cli:WorkingDirectory"] = root }).Build();
      var sut = new CliSpecRefiner(completion, Substitute.For<IRagTextSearch>(), Substitute.For<IJiraIssueReader>(),
        Substitute.For<IUserRepository>(), config, NullLogger<CliSpecRefiner>.Instance);
      var artifact = "# Tecnico - RIC-282\n## Tarefas\n- T01: preservar";
      var result = await sut.NextTurnAsync("tecnico", [], Guid.NewGuid().ToString(), artifact);
      Assert.Equal(artifact, result.Artifact);
      Assert.False(result.Ready);
      Assert.Contains("resultado esperado", result.Message);
    }
    finally
    {
      Directory.Delete(root, recursive: true);
    }
  }
  private static readonly IReadOnlyList<KeywordKnowledgeHit> NoHits = Array.Empty<KeywordKnowledgeHit>();

  private const string ArtifactBody = "<!-- FILE: spec.md -->\n# Spec\nConteudo do SDD.";

  /// <summary>Formato correto, com todas as tags fechadas.</summary>
  [Fact]
  public void Parse_ComTodasAsTagsFechadas_SeparaMensagemEArtefato()
  {
    var output =
      $"[MENSAGEM]\nPergunta 1?\n[/MENSAGEM]\n[ARTEFATO]\n{ArtifactBody}\n[/ARTEFATO]\n" +
      "[CERTEZA]80[/CERTEZA]\n[PRONTO]false[/PRONTO]";

    var result = CliSpecRefiner.Parse(output, NoHits);

    Assert.Equal("Pergunta 1?", result.Message);
    Assert.Contains("# Spec", result.Artifact);
    Assert.Equal(80, result.Certainty);
    Assert.False(result.Ready);
  }

  /// <summary>
  /// Caso real que quebrou: `[MENSAGEM]` sem fechamento, emendando em `[ARTEFATO]`.
  /// A mensagem tem que parar onde o artefato comeca.
  /// </summary>
  [Fact]
  public void Parse_SemFecharMensagem_NaoDeixaOArtefatoVazarParaAMensagem()
  {
    var output =
      $"[MENSAGEM]\nEntendi a ISSUE. Pergunta 1?\n[ARTEFATO]\n{ArtifactBody}\n[/ARTEFATO]\n" +
      "[CERTEZA]55[/CERTEZA]\n[PRONTO]false[/PRONTO]";

    var result = CliSpecRefiner.Parse(output, NoHits);

    Assert.Equal("Entendi a ISSUE. Pergunta 1?", result.Message);
    Assert.DoesNotContain("FILE: spec.md", result.Message);
    Assert.Contains("# Spec", result.Artifact);
    Assert.Equal(55, result.Certainty);
  }

  /// <summary>Artefato sem fechamento termina na proxima tag conhecida.</summary>
  [Fact]
  public void Parse_SemFecharArtefato_TerminaNaProximaTagConhecida()
  {
    var output =
      $"[MENSAGEM]\nOk.\n[/MENSAGEM]\n[ARTEFATO]\n{ArtifactBody}\n[CERTEZA]90[/CERTEZA]\n[PRONTO]true[/PRONTO]";

    var result = CliSpecRefiner.Parse(output, NoHits);

    Assert.Equal("Ok.", result.Message);
    Assert.Contains("# Spec", result.Artifact);
    Assert.DoesNotContain("CERTEZA", result.Artifact);
    Assert.Equal(90, result.Certainty);
    Assert.True(result.Ready);
  }

  /// <summary>
  /// Sem nenhuma tag, todo o texto vira mensagem — comportamento tolerante que ja existia
  /// e continua valendo para resposta conversacional simples.
  /// </summary>
  [Fact]
  public void Parse_SemNenhumaTag_UsaTodoOTextoComoMensagem()
  {
    var result = CliSpecRefiner.Parse("Resposta livre, sem delimitadores.", NoHits);

    Assert.Equal("Resposta livre, sem delimitadores.", result.Message);
    Assert.Equal(string.Empty, result.Artifact);
  }

  /// <summary>
  /// Ultima linha de defesa: mesmo sem `[MENSAGEM]`, se houver artefato ele NAO pode
  /// entrar na mensagem — e o vazamento do artefato que envenena a conversa.
  /// </summary>
  [Fact]
  public void Parse_SemTagDeMensagemMasComArtefato_NaoVazaOArtefato()
  {
    var output = $"Texto solto antes.\n[ARTEFATO]\n{ArtifactBody}\n[/ARTEFATO]\n[CERTEZA]40[/CERTEZA]";

    var result = CliSpecRefiner.Parse(output, NoHits);

    Assert.DoesNotContain("FILE: spec.md", result.Message);
    Assert.Contains("Texto solto antes.", result.Message);
    Assert.Contains("# Spec", result.Artifact);
  }

  /// <summary>
  /// A saida chegou como JSON cru da CLI e as secoes foram recortadas com
  /// <c>\n</c> e <c>\"</c> literais, quebrando a conversa e o tecnico.md na tela.
  /// </summary>
  [Fact]
  public void Parse_SaidaEscapadaComoJson_DecodificaQuebrasEAspas()
  {
    var output = @"[MENSAGEM]\nAnalisei o codigo:\n\n- causa \""raiz\""[/MENSAGEM][ARTEFATO]\n<!-- arquivo: tecnico.md -->\n# Tecnico - X\n\n## Tarefas\n- **T01** - ajustar[/ARTEFATO][CERTEZA]85[/CERTEZA][PRONTO]false[/PRONTO]";

    var result = CliSpecRefiner.Parse(output, Array.Empty<KeywordKnowledgeHit>());

    Assert.DoesNotContain(@"\n", result.Message);
    Assert.Contains("- causa \"raiz\"", result.Message);
    Assert.StartsWith("<!-- arquivo: tecnico.md -->\n# Tecnico - X\n\n## Tarefas", result.Artifact);
    Assert.Equal(85, result.Certainty);
  }

  [Fact]
  public void Parse_DocumentoQueCitaBarraN_PreservaOTexto()
  {
    var output = "[MENSAGEM]Use o separador `\\n` no CSV.\nSegunda linha.\nTerceira.[/MENSAGEM][CERTEZA]50[/CERTEZA]";

    var result = CliSpecRefiner.Parse(output, Array.Empty<KeywordKnowledgeHit>());

    Assert.Contains("`\\n`", result.Message);
  }
}

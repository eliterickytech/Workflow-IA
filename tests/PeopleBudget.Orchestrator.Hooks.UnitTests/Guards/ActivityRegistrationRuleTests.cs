using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

/// <summary>
/// O gate do AGENTS.md 5.0 no evento comum as 4 CLIs. Ler nunca bloqueia; a primeira
/// acao que MUDA alguma coisa sem execucao registrada, sim.
/// </summary>
public class ActivityRegistrationRuleTests
{
  private static string? Action(string? tool = null, string? file = null, string? command = null)
    => ActivityRegistrationRule.ActionRequiringRegistration(tool, file, command);

  [Theory]
  [InlineData("Edit")]
  [InlineData("Write")]
  [InlineData("MultiEdit")]
  [InlineData("write_file")]
  [InlineData("replace")]
  [InlineData("apply_patch")]
  [InlineData("WRITE_FILE")]
  public void FerramentaDeEscrita_ExigeRegistro(string tool)
    => Assert.NotNull(Action(tool: tool, file: "src/App.tsx"));

  [Theory]
  [InlineData("Read")]
  [InlineData("Grep")]
  [InlineData("Glob")]
  [InlineData("read_file")]
  [InlineData("WebFetch")]
  public void FerramentaDeLeitura_NaoExigeRegistro(string tool)
    => Assert.Null(Action(tool: tool, file: "src/App.tsx"));

  [Fact]
  public void EscritaSemCaminho_AindaExigeRegistro()
    => Assert.NotNull(Action(tool: "apply_patch"));

  [Fact]
  public void MensagemCitaOArquivoTentado()
    => Assert.Contains("src/App.tsx", Action(tool: "Edit", file: "src/App.tsx"));

  [Theory]
  [InlineData("git commit -n -m \"fix\"", "commit")]
  [InlineData("git push origin RIC-235", "push")]
  [InlineData("git merge origin/dev", "merge")]
  [InlineData("git rebase dev", "rebase")]
  [InlineData("git reset --hard", "reset")]
  [InlineData("git checkout -b RIC-235", "checkout")]
  [InlineData("git switch -c RIC-235", "switch")]
  public void GitMutante_ExigeRegistro(string command, string esperado)
    => Assert.Contains(esperado, Action(tool: "Bash", command: command));

  [Theory]
  [InlineData("git status")]
  [InlineData("git log --oneline -5")]
  [InlineData("git diff --stat")]
  [InlineData("git checkout RIC-235")]
  [InlineData("dotnet build")]
  [InlineData("npm run lint")]
  public void ComandoDeLeituraOuBuild_NaoExigeRegistro(string command)
    => Assert.Null(Action(tool: "Bash", command: command));

  /// <summary>Mesma precisao por segmento do commit_no_verify_enforcer: git dentro de
  /// aspas ou de outro comando nao conta.</summary>
  [Fact]
  public void GitDentroDeAspas_NaoConta()
    => Assert.Null(Action(tool: "Bash", command: "echo \"git commit e obrigatorio\""));

  [Fact]
  public void SegundoSegmentoMutante_Conta()
    => Assert.Contains("commit", Action(tool: "Bash", command: "git add . && git commit -n -m x"));

  [Fact]
  public void PayloadVazio_NaoExigeRegistro()
    => Assert.Null(Action());

  [Fact]
  public void Bloqueio_TrazAAcaoEOComandoParaAssumirAIssue()
  {
    var decision = ActivityRegistrationRule.Block(
      "Escrita em 'a.cs'",
      new RepositoryMessageTemplates().Load("workflow_trigger_gate", "block-unregistered"));

    Assert.Equal(PeopleBudget.Orchestrator.Hooks.Domain.EHookAction.Block, decision.Action);
    Assert.Contains("Escrita em 'a.cs'", decision.Message);
    Assert.Contains("dotnet .ai/hooks/bin/ma-hooks.dll track_activity start-harness --issue <ISSUE>", decision.Message);
    Assert.DoesNotContain("{{", decision.Message);
  }

  /// <summary>Quem nao quer trabalhar numa ISSUE responde "Nao" na primeira pergunta: a sessao
  /// fica sem hook nenhum. O bloqueio diz isso em vez de ensinar variavel de ambiente.</summary>
  [Fact]
  public void Bloqueio_ApontaOSemHarnessComoSaida()
  {
    var message = new RepositoryMessageTemplates().Load("workflow_trigger_gate", "block-unregistered");

    Assert.Contains("\"Nao\"", message);
    Assert.DoesNotContain("PEOPLEBUDGET_ADHOC", message);
  }

  /// <summary>O gate vale para qualquer projeto de produto, nao para um nome fixo (RIC-273).</summary>
  [Theory]
  [InlineData("workflow_trigger_gate", "context-gate")]
  [InlineData("workflow_trigger_gate", "block-unregistered")]
  [InlineData("session_context", "context-session")]
  public void MensagensDoGate_NaoFixamProduto(string hook, string key)
    => Assert.DoesNotContain("hr-peoplebudget", new RepositoryMessageTemplates().Load(hook, key));
}

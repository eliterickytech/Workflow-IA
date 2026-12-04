using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Continuidade de conversa da CLI (RIC-173): argv de sessao por ferramenta, argv do
/// caminho stdin e o fatiamento do prompt que nao cabe em argv.
/// </summary>
public class CliSessionManagerSessionArgsTests
{
  private static readonly string[] NoExtra = Array.Empty<string>();
  private static readonly Guid Session = Guid.Parse("7f3a9c21-4b8e-4d6a-9e11-2c5f8a0b1d33");

  [Theory]
  [InlineData("copilot", true)]
  [InlineData("claude", true)]
  [InlineData("codex", false)]
  [InlineData("gemini", false)]
  public void CanResumeSession_ReflectsVerifiedCapability(string tool, bool expected)
    => Assert.Equal(expected, CliSessionManager.CanResumeSession(tool));

  [Fact]
  public void Copilot_UsesSameSessionFlag_ForNewAndResumedConversations()
  {
    var opened = CliSessionManager.BuildResumeArgs(
      "copilot", "oi", new CliConversation(Session, IsNew: true), NoExtra);
    var resumed = CliSessionManager.BuildResumeArgs(
      "copilot", "oi", new CliConversation(Session, IsNew: false), NoExtra);

    Assert.Equal(opened, resumed);
    Assert.Contains("--session-id", opened);
    Assert.Contains(Session.ToString("D"), opened);
    Assert.Contains("--allow-all-tools", opened);
    Assert.Contains("--silent", opened);
    Assert.DoesNotContain(opened, a => a.Contains(' ') && a != "oi");
  }

  [Fact]
  public void Claude_CreatesWithSessionId_AndResumesWithResume()
  {
    var opened = CliSessionManager.BuildResumeArgs(
      "claude", "oi", new CliConversation(Session, IsNew: true), NoExtra);
    var resumed = CliSessionManager.BuildResumeArgs(
      "claude", "oi", new CliConversation(Session, IsNew: false), NoExtra);

    Assert.Contains("--session-id", opened);
    Assert.DoesNotContain("--resume", opened);

    Assert.Contains("--resume", resumed);
    Assert.DoesNotContain("--session-id", resumed);
  }

  [Fact]
  public void ResumeArgs_KeepAutoApproval_OtherwiseHeadlessRunHangs()
  {
    Assert.Contains("--dangerously-skip-permissions",
      CliSessionManager.BuildResumeArgs("claude", "oi", new CliConversation(Session, IsNew: true), NoExtra));
    Assert.Contains("--allow-all-tools",
      CliSessionManager.BuildResumeArgs("copilot", "oi", new CliConversation(Session, IsNew: true), NoExtra));
  }

  /// <summary>
  /// Turno de conversa tambem pede o envelope JSON (RIC-66). Sem ele o step retomado nao
  /// reporta tokens de cache, custo nem numero de voltas — justamente os numeros que provam
  /// se a retomada economiza (RIC-227, Frente 5 / RIC-232).
  /// </summary>
  [Fact]
  public void ResumeArgs_Claude_CarryJsonEnvelopeWhenAsked()
  {
    var args = CliSessionManager.BuildResumeArgs(
      "claude", "oi", new CliConversation(Session, IsNew: false), NoExtra, jsonOutput: true);

    Assert.Contains("--output-format", args);
    Assert.Contains("stream-json", args);
    Assert.Contains("--verbose", args);
    Assert.Contains("--resume", args);
  }

  [Fact]
  public void ResumeArgs_Claude_OmitJsonEnvelopeByDefault()
    => Assert.DoesNotContain(
      "--output-format",
      CliSessionManager.BuildResumeArgs(
        "claude", "oi", new CliConversation(Session, IsNew: false), NoExtra));

  [Fact]
  public void ResumeArgs_RejectToolWithoutSessionSupport()
    => Assert.Throws<ArgumentException>(() => CliSessionManager.BuildResumeArgs(
      "gemini", "oi", new CliConversation(Session, IsNew: true), NoExtra));

  [Fact]
  public void StdinArgs_CarryAutoApproval_AndOmitThePrompt()
  {
    var claude = CliSessionManager.BuildStdinArgs("claude", conversation: null, NoExtra);

    Assert.Contains("--print", claude);
    Assert.Contains("--dangerously-skip-permissions", claude);
    Assert.DoesNotContain("--", claude);
  }

  [Fact]
  public void StdinArgs_Claude_KeepsSessionContinuity()
  {
    var opened = CliSessionManager.BuildStdinArgs("claude", new CliConversation(Session, IsNew: true), NoExtra);
    var resumed = CliSessionManager.BuildStdinArgs("claude", new CliConversation(Session, IsNew: false), NoExtra);

    Assert.Contains("--session-id", opened);
    Assert.Contains("--resume", resumed);
    Assert.Contains(Session.ToString("D"), resumed);
  }

  [Fact]
  public void StdinArgs_Codex_ReadsPromptFromDash()
  {
    var args = CliSessionManager.BuildStdinArgs("codex", conversation: null, NoExtra);

    Assert.Equal("exec", args[0]);
    Assert.Equal("-", args[^1]);
    Assert.Contains("--dangerously-bypass-approvals-and-sandbox", args);
  }

  /// <summary>
  /// O copilot LE do stdin — medido em 04/08: <c>copilot --allow-all-tools</c> sem <c>-p</c>,
  /// com o prompt no stdin, respondeu exit 0 para 23.750 caracteres.
  ///
  /// <para>Estava fora da lista por premissa nao verificada, e o custo apareceu: tres execucoes
  /// seguidas da mesma atividade morreram com "o prompt tem 43.368 caracteres e a CLI so aceita
  /// ate 30.000", sem que houvesse impedimento real (RIC-227, Frente 12).</para>
  /// </summary>
  [Fact]
  public void StdinArgs_Copilot_OmitsThePromptAndKeepsAutoApproval()
  {
    var args = CliSessionManager.BuildStdinArgs("copilot", conversation: null, NoExtra);

    Assert.Contains("--allow-all-tools", args);
    Assert.DoesNotContain("-p", args);
  }

  [Fact]
  public void StdinArgs_Copilot_KeepsSessionContinuity()
  {
    var opened = CliSessionManager.BuildStdinArgs("copilot", new CliConversation(Session, IsNew: true), NoExtra);
    var resumed = CliSessionManager.BuildStdinArgs("copilot", new CliConversation(Session, IsNew: false), NoExtra);

    Assert.Contains("--session-id", opened);
    Assert.Contains("--resume", resumed);
  }

  /// <summary>gemini segue sem transbordo ate ser medido do mesmo jeito: chutar suporte
  /// quebraria toda execucao de workflow, nao so um turno.</summary>
  [Fact]
  public void StdinArgs_RejectToolWithoutValidatedStdin()
    => Assert.Throws<ArgumentException>(
      () => CliSessionManager.BuildStdinArgs("gemini", conversation: null, NoExtra));

  [Fact]
  public void SplitPrompt_KeepsEveryChunkWithinTheLimit()
  {
    var prompt = string.Join('\n', Enumerable.Range(0, 500).Select(i => new string('x', 90) + i));

    var chunks = CliSessionManager.SplitPrompt(prompt, 1000);

    Assert.True(chunks.Count > 1);
    Assert.All(chunks, c => Assert.True(c.Length <= 1000, $"fatia com {c.Length} caracteres"));
  }

  [Fact]
  public void SplitPrompt_LosesNothing()
  {
    var prompt = string.Join('\n', Enumerable.Range(0, 200).Select(i => $"linha {i} com algum conteudo"));

    var rejoined = string.Join('\n', CliSessionManager.SplitPrompt(prompt, 300));

    Assert.Equal(prompt, rejoined);
  }

  [Fact]
  public void SplitPrompt_BreaksLineOnlyWhenTheLineItselfExceedsTheLimit()
  {
    var chunks = CliSessionManager.SplitPrompt(new string('y', 250), 100);

    Assert.Equal(3, chunks.Count);
    Assert.Equal(250, chunks.Sum(c => c.Length));
  }

  [Fact]
  public void SplitPrompt_ShortPromptStaysWhole()
  {
    var chunks = CliSessionManager.SplitPrompt("curto", 1000);

    Assert.Single(chunks);
    Assert.Equal("curto", chunks[0]);
  }
}

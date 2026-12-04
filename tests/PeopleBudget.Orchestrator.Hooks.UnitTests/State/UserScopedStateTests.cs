using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.State;

/// <summary>
/// Segregacao do estado local por usuario (RIC-253).
///
/// <para>Uma maquina atende varias contas: no caso que originou isto, quatro do mesmo operador
/// — uma por projeto — mais a de outra pessoa. As sessoes ja eram por usuario desde a RIC-136;
/// o projeto ativo e a execucao ativa continuaram globais e vazavam entre contas.</para>
///
/// <para>O vazamento nao aparece como erro: em 07/09/2026 o projeto gravado pela conta de
/// peoplebudget seguiu valendo apos o login com a conta de workflow, e os guardrails passaram a
/// decidir com o projeto errado — bloqueando trabalho legitimo sem nada indicar a causa.</para>
/// </summary>
public class UserScopedStateTests : IDisposable
{
  private readonly string _home =
    Path.Combine(Path.GetTempPath(), "pb-" + Guid.NewGuid().ToString("N"));

  public void Dispose()
  {
    try { if (Directory.Exists(_home)) Directory.Delete(_home, recursive: true); }
    catch (Exception) { }
  }

  /// <summary>Leitor de sessao com um usuario fixo (ou nenhum).</summary>
  private sealed class SessaoDe(Guid? userId) : IUserSessionReader
  {
    public UserSessionResolution Resolve()
      => userId is { } id
        ? new UserSessionResolution(
            new UserSession(id, "token", DateTimeOffset.UtcNow.AddHours(1), "u@x", "p"), "ok")
        : new UserSessionResolution(null, "sem sessao");

    public string? GetValidToken() => userId is null ? null : "token";
  }

  private PeopleBudgetHomeState Estado(Guid? userId) => new(new SessaoDe(userId), _home);

  /// <summary>
  /// O ponto do card: o que uma conta escolhe NAO pode ser lido pela outra. Duas contas do
  /// mesmo operador, projetos diferentes, sem interferencia.
  /// </summary>
  [Fact]
  public void ProjetoDeUmUsuario_NaoVazaParaOutro()
  {
    var peoplebudget = Guid.NewGuid();
    var workflow = Guid.NewGuid();

    Estado(peoplebudget).Save("hr-peoplebudget", Guid.NewGuid().ToString("D"));
    Estado(workflow).Save("workflowai", Guid.NewGuid().ToString("D"));

    Assert.Equal("hr-peoplebudget", Estado(peoplebudget).CurrentSlug);
    Assert.Equal("workflowai", Estado(workflow).CurrentSlug);
  }

  /// <summary>
  /// Execucao ativa tambem e por conta: sem isso, a atividade de um projeto trava os
  /// guardrails de outro, que foi o efeito observado em 07/09.
  /// </summary>
  [Fact]
  public void ExecucaoDeUmUsuario_NaoApareceParaOutro()
  {
    var dono = Guid.NewGuid();
    var outro = Guid.NewGuid();

    Estado(dono).Write(new ActiveExecutionSnapshot(
      "RIC-1", Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"), "2026-09-07T10:00:00Z"));

    Assert.True(Estado(dono).HasActiveExecution);
    Assert.Equal("RIC-1", Estado(dono).ActiveIssue);
    Assert.False(Estado(outro).HasActiveExecution);
    Assert.Null(Estado(outro).ActiveIssue);
  }

  /// <summary>Limpar o estado de uma conta nao encerra a atividade da outra.</summary>
  [Fact]
  public void LimparUmaConta_NaoEncerraAOutra()
  {
    var a = Guid.NewGuid();
    var b = Guid.NewGuid();
    var snap = (string issue) => new ActiveExecutionSnapshot(
      issue, Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"), "2026-09-07T10:00:00Z");

    Estado(a).Write(snap("RIC-A"));
    Estado(b).Write(snap("RIC-B"));

    Estado(a).Clear();

    Assert.False(Estado(a).HasActiveExecution);
    Assert.Equal("RIC-B", Estado(b).ActiveIssue);
  }

  /// <summary>
  /// O estado que ja existia na raiz e ADOTADO pelo usuario corrente. Sem isso, quem estivesse
  /// no meio de uma atividade quando a versao subisse veria "sem execucao" — e os guardrails
  /// bloqueariam o trabalho em andamento.
  /// </summary>
  [Fact]
  public void EstadoGlobalPreExistente_EAdotadoPeloUsuarioCorrente()
  {
    Directory.CreateDirectory(_home);
    File.WriteAllText(
      Path.Combine(_home, "active-execution.json"),
      """{"issue":"RIC-ANTIGA","activityId":"a","executionId":"e","startedAt":"2026-09-01T10:00:00Z"}""");

    var usuario = Guid.NewGuid();

    Assert.Equal("RIC-ANTIGA", Estado(usuario).ActiveIssue);
    Assert.False(
      File.Exists(Path.Combine(_home, "active-execution.json")),
      "o global e MOVIDO, nao copiado: manter os dois recria a ambiguidade que isto remove");
  }

  /// <summary>
  /// O projeto global NAO e adotado: ele pertence a conta que logou por ultimo e e reescrito
  /// pelo session_context a cada sessao. Adota-lo levaria o projeto de outra conta para a
  /// atual — o proprio vazamento que esta segregacao fecha.
  /// </summary>
  [Fact]
  public void ProjetoGlobalDeOutraConta_NaoEAdotado()
  {
    Directory.CreateDirectory(_home);
    File.WriteAllText(
      Path.Combine(_home, "active-project.json"),
      """{"slug":"hr-peoplebudget","projectId":"b6008ca7-96ed-4c92-bb4b-8a28c9740d51"}""");

    Assert.Null(Estado(Guid.NewGuid()).CurrentSlug);
    Assert.True(
      File.Exists(Path.Combine(_home, "active-project.json")),
      "o global fica onde esta ate ser sobrescrito; o que nao pode e virar o projeto de outra conta");
  }

  /// <summary>
  /// Sem sessao legivel o caminho degrada para a raiz — e onde o estado sempre esteve, e e o
  /// que mantem funcionando quem ainda nao logou.
  /// </summary>
  [Fact]
  public void SemSessao_UsaOCaminhoGlobal()
  {
    Estado(null).Write(new ActiveExecutionSnapshot(
      "RIC-SEM-LOGIN", Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"), "2026-09-07T10:00:00Z"));

    Assert.True(File.Exists(Path.Combine(_home, "active-execution.json")));
    Assert.Equal("RIC-SEM-LOGIN", Estado(null).ActiveIssue);
  }
}

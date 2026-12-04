using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// RIC-272: o aviso de "sessao fora do workspace" dependia do NOME da pasta
/// (<c>hr-workflow-ai</c>) e disparava dentro de um clone com outro nome. Vale o que a sessao
/// enxerga: os marcadores do hub.
/// </summary>
public sealed class CheckWorkspaceHookTests : IDisposable
{
  private readonly string _root = Path.Combine(Path.GetTempPath(), $"cw-{Guid.NewGuid():N}");
  private readonly IWorkspace _workspace = Substitute.For<IWorkspace>();
  private readonly IMessageTemplates _templates = Substitute.For<IMessageTemplates>();

  public CheckWorkspaceHookTests()
  {
    Directory.CreateDirectory(_root);
    _templates.Load(Arg.Any<string>(), Arg.Any<string>()).Returns("fora do hub: {{CWD}}");
  }

  public void Dispose()
  {
    try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
  }

  private HookDecision RunAt(string cwd)
    => new CheckWorkspaceHook(_workspace, _templates)
      .Execute(new HookPayload(HookEventName: "SessionStart", Cwd: cwd));

  [Fact]
  public void HubComQualquerNome_NaoAvisa()
  {
    var hub = Path.Combine(_root, "Workflow-IA");
    Directory.CreateDirectory(Path.Combine(hub, ".ai"));
    File.WriteAllText(Path.Combine(hub, "CLAUDE.md"), "#");
    var subfolder = Path.Combine(hub, "src", "backend");
    Directory.CreateDirectory(subfolder);

    Assert.Equal(EHookAction.Allow, RunAt(subfolder).Action);
  }

  [Fact]
  public void PastaSemOsMarcadores_Avisa()
  {
    var elsewhere = Path.Combine(_root, "hr-workflow-ai-copia-sem-marcadores");
    Directory.CreateDirectory(elsewhere);

    var decision = RunAt(elsewhere);

    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Contains(elsewhere, decision.Message);
  }
}

using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// SessionStart — verifica se a sessao enxerga o hub do orquestrador (<c>CLAUDE.md</c> +
/// <c>.ai/</c>). Se nao, injeta o aviso como contexto da sessao.
///
/// <para>Ate a RIC-272 a verificacao era o nome da pasta: o cwd precisava conter
/// <c>hr-workflow-ai</c>. Um clone com outro nome — este repositorio mora em
/// <c>Workflow-IA</c> — recebia o aviso "sessao fora do workspace do orquestrador" estando
/// dentro dele, e a sessao comecava com uma instrucao falsa. O que importa nao e o nome, e se
/// os marcadores do hub estao ao alcance, a mesma regra do
/// <see cref="Shared.IO.RepositoryRootLocator"/> que o resto do sistema ja usa.</para>
/// </summary>
public sealed class CheckWorkspaceHook(IWorkspace workspace, IMessageTemplates templates) : IHook
{
  /// <summary>Arquivo .code-workspace do ecossistema. Sobrescrevivel pela env
  /// <c>PEOPLEBUDGET_WORKSPACE_FILE</c> (caminho por maquina/projeto). Sem env,
  /// retorna apenas o nome do arquivo (dica agnostica de maquina) — nunca um
  /// caminho absoluto hardcoded, que quebraria em outro layout de disco.</summary>
  public static string WorkspaceFile()
  {
    var env = Environment.GetEnvironmentVariable("PEOPLEBUDGET_WORKSPACE_FILE");
    return string.IsNullOrWhiteSpace(env)
      ? "full-ecosystem.code-workspace"
      : env.Trim();
  }

  public string Name => "check_workspace";

  public HookDecision Execute(HookPayload payload)
  {
    var cwd = payload.Cwd ?? Environment.CurrentDirectory;
    if (Shared.IO.RepositoryRootLocator.TryLocate(cwd) is not null)
      return HookDecision.Allow();

    return HookDecision.Context(TemplateText.Substitute(
      templates.Load(Name, "context-wrong-workspace"),
      ("CWD", cwd), ("WORKSPACE_FILE", WorkspaceFile()), ("SLUG", workspace.Slug)),
      eventName: "SessionStart");
  }
}

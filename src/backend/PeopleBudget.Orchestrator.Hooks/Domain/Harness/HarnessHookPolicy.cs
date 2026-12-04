namespace PeopleBudget.Orchestrator.Hooks.Domain.Harness;

/// <summary>
/// Chave da sessao no estado do harness: o id que a CLI manda, so com caracteres seguros para nome
/// de arquivo, ou <c>default</c> quando a CLI nao manda id. Hook e comando usam a mesma regra, e por
/// isso a resposta gravada pelo comando e a lida pelo hook sempre batem.
/// </summary>
public static partial class HarnessSessionKey
{
  [System.Text.RegularExpressions.GeneratedRegex(@"[^A-Za-z0-9_-]")]
  private static partial System.Text.RegularExpressions.Regex UnsafeCharacters();

  /// <summary>Chave normalizada.</summary>
  /// <param name="sessionId">Id da sessao da CLI.</param>
  public static string Of(string? sessionId)
  {
    var key = UnsafeCharacters().Replace((sessionId ?? string.Empty).Trim(), string.Empty);
    if (key.Length > 100) key = key[..100];
    return key.Length == 0 ? "default" : key;
  }
}

/// <summary>Se a sessao usa o harness (orquestrador no ar, atividade, workflow e tracking).</summary>
public enum EHarnessMode
{
  /// <summary>A pessoa ainda nao respondeu: so a pergunta, sem API e sem nenhum outro hook.</summary>
  Undecided = 0,
  /// <summary>Sessao integrada ao orquestrador.</summary>
  On = 1,
  /// <summary>Sessao sem harness: nenhum hook, nenhuma API, nenhum MCP. So o aviso do modo.</summary>
  Off = 2,
}

/// <summary>
/// Quais hooks rodam em cada modo do harness.
///
/// <para>Os hooks fazem duas coisas diferentes. Os de ORQUESTRACAO existem por causa do
/// orquestrador: contexto da sessao lido da API, gate de atividade e workflow, escopo de arquivos
/// da ISSUE, sincronia e fechamento de etapa, lembretes de memoria. Sem harness eles nao tem o que
/// fazer, e alguns atrapalham: o escopo de arquivos de uma ISSUE antiga barra qualquer gravacao.
/// Os de PROTECAO guardam o repositorio com ou sem orquestrador: segredo em arquivo, push direto
/// em branch compartilhada, commit sem hook, comentario inline, MCP fora do gateway.</para>
///
/// <para>"Nao" na primeira pergunta quer dizer usar o modelo para outra coisa, sem nada do harness:
/// nesse modo nao roda hook nenhum, nem os de protecao. Antes da resposta tambem nao: a sessao so
/// pergunta, sem chamar a API, porque quem ainda vai responder "Nao" nao subiu orquestrador.</para>
///
/// <para>Um terceiro grupo roda em qualquer modo porque e ele quem diz ao modelo qual modo vale:
/// o <c>session_context</c> pergunta, injeta o contexto do orquestrador ou avisa que a sessao
/// esta sem harness. Se ele saisse junto, a sessao desligada comecaria sem bloco nenhum, e a cada
/// retomada ou compactacao o <c>AGENTS.md</c> faria a pergunta de novo. Ele nao chama a API fora do
/// modo ligado.</para>
///
/// <para>Todo hook do despacho precisa estar em exatamente uma das tres listas; o teste de
/// inventario cobra isso, para hook novo nao entrar sem alguem decidir de que lado ele fica.</para>
/// </summary>
public static class HarnessHookPolicy
{
  /// <summary>Hooks que rodam em qualquer modo e mudam o que fazem conforme o modo.</summary>
  public static readonly IReadOnlySet<string> ModeAwareHooks = new HashSet<string>(StringComparer.Ordinal)
  {
    "session_context",
  };

  /// <summary>Hooks que so fazem sentido com o orquestrador.</summary>
  public static readonly IReadOnlySet<string> OrchestrationHooks = new HashSet<string>(StringComparer.Ordinal)
  {
    "check_workspace",
    "check_hooks_build",
    "stack_doc_mirror",
    "execution_state_sync",
    "workflow_trigger_gate",
    "file_scope_guard",
    "mongo_review_guard",
    "branch_name_guard",
    "tool_approval_gate",
    "memory_update_reminder",
    "issue_closure_validator",
    "delivery_coverage_gate",
    "gate_decision_reminder",
    "verify_with_git_diff",
    "usage_tracker",
  };

  /// <summary>Hooks que protegem o repositorio em qualquer modo.</summary>
  public static readonly IReadOnlySet<string> ProtectionHooks = new HashSet<string>(StringComparer.Ordinal)
  {
    "mcp_gateway_only",
    "commit_no_verify_enforcer",
    "push_guard",
    "no_inline_comments",
    "ascii_markdown_guard",
    "skill_mirror_guard",
    "no_inline_issue_id",
    "secret_scan",
    "agent_definition_validator",
    "prettier_pollution_detector",
    "model_call_budget",
  };

  /// <summary>Hooks planejados para o evento que rodam no modo informado, na ordem do plano.</summary>
  /// <param name="planned">Hooks do plano do evento.</param>
  /// <param name="mode">Modo do harness desta sessao.</param>
  public static IReadOnlyList<string> Filter(IReadOnlyList<string> planned, EHarnessMode mode)
    => mode == EHarnessMode.On
      ? planned
      : planned.Where(ModeAwareHooks.Contains).ToList();

  /// <summary>Telemetria vai para a API do orquestrador: so com o harness ligado.</summary>
  /// <param name="mode">Modo do harness desta sessao.</param>
  public static bool SendsTelemetry(EHarnessMode mode) => mode == EHarnessMode.On;
}

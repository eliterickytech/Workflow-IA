using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Despacho por evento (RIC-261): o harness chama uma vez, o plano decide quais guards rodam.
///
/// <para>O que precisa ficar provado aqui e o RECORTE POR FERRAMENTA. Enquanto ele morava no
/// campo <c>matcher</c> de quatro JSONs, os harnesses divergiram sem ninguem notar — o Gemini
/// nao rodava <c>file_scope_guard</c> em shell e o Claude rodava. Guard que nao dispara nao
/// produz erro: produz silencio.</para>
/// </summary>
public class HookEventPlanTests
{
  [Theory]
  [InlineData("Write")]
  [InlineData("Edit")]
  [InlineData("MultiEdit")]
  [InlineData("apply_patch")]
  [InlineData("write_file")]
  [InlineData("replace")]
  public void FerramentaDeEscrita_AcionaOsGuardsDeConteudo(string tool)
  {
    var hooks = HookEventPlan.HooksFor("PreToolUse", tool);

    Assert.Contains("no_inline_comments", hooks);
    Assert.Contains("file_scope_guard", hooks);
    Assert.Contains("workflow_trigger_gate", hooks);
  }

  [Theory]
  [InlineData("Bash")]
  [InlineData("shell")]
  [InlineData("local_shell")]
  [InlineData("run_shell_command")]
  [InlineData("exec_command")]
  [InlineData("shell_command")]
  public void FerramentaDeShell_AcionaOsGuardsDeGit(string tool)
  {
    var hooks = HookEventPlan.HooksFor("PreToolUse", tool);

    Assert.Contains("push_guard", hooks);
    Assert.Contains("branch_name_guard", hooks);
    Assert.Contains("commit_no_verify_enforcer", hooks);
    Assert.Contains("mongo_review_guard", hooks);
  }

  /// <summary>
  /// O caso que motivou unificar: o <c>file_scope_guard</c> cobre shell TAMBEM. Enquanto so
  /// via Write e Edit, bloquear a escrita nao impedia nada — bastava gravar o mesmo arquivo
  /// com <c>cat &gt; arquivo</c>.
  /// </summary>
  [Theory]
  [InlineData("Bash")]
  [InlineData("run_shell_command")]
  public void FileScopeGuard_CobreShellEmTodosOsHarnesses(string tool)
    => Assert.Contains("file_scope_guard", HookEventPlan.HooksFor("PreToolUse", tool));

  [Fact]
  public void FerramentaDeEscrita_NaoAcionaGuardDeGit()
  {
    var hooks = HookEventPlan.HooksFor("PreToolUse", "Write");

    Assert.DoesNotContain("push_guard", hooks);
    Assert.DoesNotContain("commit_no_verify_enforcer", hooks);
  }

  [Fact]
  public void Shell_NaoAcionaGuardDeConteudoDeArquivo()
    => Assert.DoesNotContain("no_inline_comments", HookEventPlan.HooksFor("PreToolUse", "Bash"));

  /// <summary>
  /// Ferramenta que nenhum guard cobre (leitura, busca) nao roda nada — e o caso mais comum
  /// numa sessao, e o que mantem o custo do despacho perto de zero.
  /// </summary>
  [Fact]
  public void FerramentaSemGuard_NaoRodaNada()
    => Assert.Empty(HookEventPlan.HooksFor("PreToolUse", "Read"));

  /// <summary>Tool MCP aciona o guard do gateway nos nomes que cada CLI usa, e so ele.</summary>
  [Theory]
  [InlineData("mcp__claude_ai_Linear__save_comment")]
  [InlineData("mcp__peoplebudget__orchestrator__product_db_find")]
  [InlineData("mcp_drawio_open_drawio_xml")]
  [InlineData("github-mcp-server-get_file_contents")]
  [InlineData("ReadMcpResourceTool")]
  public void ToolMcp_AcionaOGuardDoGateway(string toolName)
    => Assert.Equal(["mcp_gateway_only"], HookEventPlan.HooksFor("PreToolUse", toolName));

  /// <summary>O Gemini chama <c>BeforeTool</c>/<c>AfterTool</c> o que os outros chamam
  /// <c>PreToolUse</c>/<c>PostToolUse</c>.</summary>
  [Theory]
  [InlineData("BeforeTool", "PreToolUse")]
  [InlineData("AfterTool", "PostToolUse")]
  public void ApelidoDeEventoDoGemini_ResolveParaOMesmoPlano(string alias, string canonical)
    => Assert.Equal(
      HookEventPlan.HooksFor(canonical, "write_file"),
      HookEventPlan.HooksFor(alias, "write_file"));

  /// <summary>RIC-272: os eventos de ciclo de vida de Gemini e Copilot tambem tem outro nome.
  /// Sem o apelido, o gate de workflow e os guards de fechamento nao rodavam neles.</summary>
  [Theory]
  [InlineData("BeforeAgent", "UserPromptSubmit")]
  [InlineData("AfterAgent", "Stop")]
  [InlineData("userPromptSubmitted", "UserPromptSubmit")]
  [InlineData("agentStop", "Stop")]
  public void ApelidoDeCicloDeVida_ResolveParaOMesmoPlano(string alias, string canonical)
  {
    Assert.True(HookEventPlan.IsEvent(alias));
    Assert.Equal(HookEventPlan.HooksFor(canonical, null), HookEventPlan.HooksFor(alias, null));
    Assert.NotEmpty(HookEventPlan.HooksFor(alias, null));
  }

  /// <summary>O Copilot escreve o evento em camelCase no arquivo dele.</summary>
  [Fact]
  public void NomeDeEventoEInsensivelACaixa()
    => Assert.Equal(
      HookEventPlan.HooksFor("PreToolUse", "Write"),
      HookEventPlan.HooksFor("preToolUse", "Write"));

  [Fact]
  public void EventoSemFerramenta_RodaTodosOsHooksDoPlano()
  {
    var hooks = HookEventPlan.HooksFor("SessionStart", toolName: null);

    Assert.Contains("session_context", hooks);
    Assert.Contains("check_workspace", hooks);
    Assert.Equal(5, hooks.Count);
  }

  /// <summary>
  /// Evento desconhecido devolve vazio em vez de lancar: um harness que invente um evento
  /// novo nao pode derrubar a sessao de quem o usa.
  /// </summary>
  [Fact]
  public void EventoDesconhecido_NaoLancaEDevolveVazio()
  {
    Assert.Empty(HookEventPlan.HooksFor("EventoQueNaoExiste", "Write"));
    Assert.False(HookEventPlan.IsEvent("EventoQueNaoExiste"));
  }

  /// <summary>
  /// A ordem e contrato: o gate de atividade vem antes dos guards de conteudo, para que a
  /// recusa por falta de registro apareca antes de uma reclamacao sobre o texto do arquivo.
  /// </summary>
  [Fact]
  public void GateDeAtividade_VemAntesDosGuardsDeConteudo()
  {
    var hooks = HookEventPlan.HooksFor("PreToolUse", "Write");

    Assert.True(
      hooks.ToList().IndexOf("workflow_trigger_gate") < hooks.ToList().IndexOf("no_inline_comments"),
      "O gate de atividade tem que vir antes dos guards de conteudo.");
  }
}

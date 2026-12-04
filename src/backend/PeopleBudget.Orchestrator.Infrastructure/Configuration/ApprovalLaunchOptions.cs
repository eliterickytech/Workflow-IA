namespace PeopleBudget.Orchestrator.Infrastructure.Configuration;

/// <summary>
/// Configuracao (secao <c>Approval</c>) da integracao de LAUNCH do gate de aprovacao: o segredo
/// compartilhado injetado no processo da CLI e o opt-in que wira o hook PreToolUse na sessao lancada.
/// Le a MESMA secao que o servico de approval (o <c>Token</c> tem de casar com o do controller).
/// </summary>
public sealed class ApprovalLaunchOptions
{
  public const string SectionName = "Approval";

  /// <summary>
  /// Segredo compartilhado do gate. Injetado como env <c>PB_APPROVAL_TOKEN</c> no processo da CLI
  /// lancada e validado pelo controller (header <c>X-Approval-Token</c>). Vazio = guard aberto (dev).
  /// </summary>
  public string? Token { get; set; }

  /// <summary>
  /// Opt-in (default false): quando true, a sessao lancada (Claude/Gemini/Copilot) recebe o hook do
  /// gate wirado no formato daquela CLI (Claude <c>PreToolUse</c> via --settings; Gemini
  /// <c>BeforeTool</c> em .gemini/settings.json + --approval-mode=yolo; Copilot <c>preToolUse</c> em
  /// .github/copilot/settings.json). Desligado por padrao para nao alterar a invocacao da CLI sem
  /// validacao do operador (a fiacao e especifica de cada CLI e alguns contratos estao em preview).
  /// </summary>
  public bool InjectToolGate { get; set; }

  /// <summary>Caminho do executavel ma-hooks. Vazio = &lt;cwd&gt;/.ai/hooks/bin/ma-hooks.dll.</summary>
  public string? HooksExecutablePath { get; set; }

  /// <summary>Timeout do hook no settings da CLI (ms). Default 180000 (plan.md sec.12.7).</summary>
  public int HookTimeoutMs { get; set; } = 180_000;
}

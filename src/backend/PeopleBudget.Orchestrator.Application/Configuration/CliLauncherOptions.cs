namespace PeopleBudget.Orchestrator.Application.Configuration;

/// <summary>
/// Configuracao do launcher de CLIs (Claude / Codex / Gemini / Copilot).
/// Mapeia o nome curto da CLI para o EXECUTAVEL ABSOLUTO. Quando o path
/// esta configurado, o CliSessionManager spawna o executavel direto via
/// PTY, sem envolver em cmd.exe /c — evita problemas de quoting com
/// prompts cheios de caracteres especiais ([], (), +, etc).
///
/// Caso o path nao esteja configurado, o CliSessionManager cai no caminho
/// legado: cmd.exe /c "claude --print \"...\"". Funciona, mas o quoting
/// pode quebrar com prompts complexos.
///
/// Exemplo de appsettings.Development.json:
///   "Cli": {
///     "Executables": {
///       "claude":  "C:\\Users\\you\\.local\\bin\\claude.exe",
///       "codex":   "C:\\Users\\you\\AppData\\Roaming\\npm\\codex.cmd"
///     }
///   }
/// </summary>
public class CliLauncherOptions
{
  public const string SectionName = "Cli";

  /// <summary>Mapa cli-name -> caminho absoluto do executavel. Case-insensitive.</summary>
  public Dictionary<string, string> Executables { get; set; } =
    new(StringComparer.OrdinalIgnoreCase);

  /// <summary>Working directory que a CLI deve enxergar como "raiz" quando
  /// iniciada via /hubs/cli (Rodar no Portal). Tipicamente a raiz do repo
  /// onde estao AGENTS.md/.ai/CLAUDE.md. Se vazio, o CliHub tenta detectar
  /// auto (sobe diretorios procurando AGENTS.md + .ai) e cai no cwd do
  /// processo da API como ultimo recurso.</summary>
  public string? WorkingDirectory { get; set; }

  /// <summary>
  /// Esforco de raciocinio das CLIs que aceitam o argumento (RIC-257): <c>low</c>,
  /// <c>medium</c>, <c>high</c>, <c>xhigh</c> ou <c>max</c>.
  ///
  /// <para>Regula quantos blocos de raciocinio o modelo produz antes de agir — e e por isso que
  /// mexe no custo. Nao pelo que o raciocinio escreve: medido na DRHORCAMENTO-9532, toda a saida
  /// da execucao foi 0,37% do consumo. Pelo PEDAGIO: cada bloco e uma ida ao modelo, e cada ida
  /// relê a janela inteira, que ali estava em 313 mil tokens em media. Foram 116 blocos de
  /// raciocinio para 52 acoes, e os 116 pagaram o pedagio.</para>
  ///
  /// <para>Vazio nao passa o argumento e deixa a ferramenta usar o proprio padrao — o
  /// comportamento anterior a esta configuracao. Hoje o valor default e <c>medium</c>, escolha
  /// do operador em 08/09/2026.</para>
  ///
  /// <para><b>So a CLI claude aceita.</b> Para codex, gemini e copilot o argumento nao existe e
  /// e omitido; nao ha equivalente a emular.</para>
  /// </summary>
  public string Effort { get; set; } = "medium";

  /// <summary>
  /// Teto de voltas de UMA invocacao de CLI (RIC-271). Ao passar dele o orquestrador encerra o
  /// processo e o step falha com o motivo, sem nova tentativa.
  ///
  /// <para>E o limite que faltava: o custo segue voltas vezes janela acumulada, e as voltas
  /// acontecem dentro do step — 103 do ExpertDeveloper na DRHORCAMENTO-9532, que sozinhas
  /// reenviaram 33,7 dos 54 milhoes de tokens da execucao. Os tetos em dolar e em token so sao
  /// conferidos ENTRE steps, e nenhuma das quatro CLIs tem teto de voltas proprio.</para>
  ///
  /// <para>Vale para claude e gemini, que emitem eventos validados; codex e copilot seguem sem
  /// teto de voltas, protegidos so pelos tetos entre steps. Zero desliga.</para>
  /// </summary>
  public int MaxTurnsPerStep { get; set; }
}

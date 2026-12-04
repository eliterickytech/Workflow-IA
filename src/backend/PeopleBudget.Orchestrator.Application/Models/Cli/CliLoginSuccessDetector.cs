using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;

namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Reconhece, na saida do PTY de uma sessao de LOGIN, o callback da CLI dizendo que a
/// autenticacao foi concluida (ex.: "Logged in as ...", "Authentication successful").
/// E o gatilho que grava <c>authenticated=true</c> no snapshot do usuario SEM depender
/// do processo encerrar nem de um smoke test posterior — o copilot, por exemplo, nao tem
/// subcomando de status e o smoke pode falhar por motivos alheios ao login.
///
/// <para>Os padroes sao POSITIVOS e especificos: frases como "not logged in",
/// "authentication failed" ou "authentication unsuccessful" nao casam. A checagem roda
/// sobre o texto ja sem sequencias ANSI (<see cref="StripAnsi"/>), porque o PTY entrega
/// cores/cursor embutidos no chunk.</para>
/// </summary>
public static class CliLoginSuccessDetector
{
  private static readonly Regex AnsiSequences = new(
    @"\x1B(\[[0-9;?]*[ -/]*[@-~]|\][^\x07\x1B]*(\x07|\x1B\\)?|[@-Z\\-_])",
    RegexOptions.Compiled);

  private static readonly Regex SuccessPatterns = new(
    @"(?<!not\s)logged in as"
    + @"|login succe(eded|ssful|ss)"
    + @"|successfully (logged in|authenticated|signed in|connected)"
    + @"|authentication (successful|complete|succeeded)"
    + @"|you('re| are) now (logged in|authenticated|signed in)"
    + @"|(?<!not\s)signed in as",
    RegexOptions.Compiled | RegexOptions.IgnoreCase);

  /// <summary>Remove sequencias de escape ANSI (CSI/OSC/teclas) e retornos de carro,
  /// deixando so o texto que o usuario ve no terminal.</summary>
  public static string StripAnsi(string text)
    => string.IsNullOrEmpty(text) ? string.Empty : AnsiSequences.Replace(text, string.Empty).Replace("\r", string.Empty);

  /// <summary>True quando a saida acumulada da sessao de login contem uma frase de
  /// sucesso de autenticacao. Recebe o texto CRU do PTY (faz o strip internamente).</summary>
  public static bool IsLoginSuccess(string rawOutput)
    => !string.IsNullOrEmpty(rawOutput) && SuccessPatterns.IsMatch(StripAnsi(rawOutput));

  /// <summary>
  /// True quando exit 0 da sessao de login PROVA autenticacao: claude/codex/copilot expoem
  /// subcomando dedicado de login, que so encerra com 0 apos concluir o fluxo. O gemini NAO
  /// entra — o "login" dele e a sessao interativa (REPL), que retorna 0 so por sair.
  /// </summary>
  public static bool ExitCodeConfirmsLogin(string cliTool)
    => !string.Equals(cliTool?.Trim(), "gemini", StringComparison.OrdinalIgnoreCase);
}

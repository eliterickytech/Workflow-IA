using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;

/// <summary>
/// Extrai o resumo em linguagem comum que o agente escreve para quem acompanha a execucao
/// pela tela (RIC-227, Frente 2). O texto tecnico do agente continua sendo guardado
/// inteiro no resultado do step; o que a tela mostra passa a ser este resumo.
///
/// O template do bloco vive em `shared_instructions` (categoria `user-summary`), nao aqui:
/// mudar o que o operador le e edicao de dado no banco, nao release de codigo. Este parser
/// so conhece a cerca.
///
/// Sem bloco emitido, devolve null e quem chama cai na saida crua — um agente que ignore a
/// instrucao piora a leitura, mas nao quebra a execucao.
/// </summary>
public static class UserSummaryParser
{
  private const string BlockPattern = "```resumo-usuario\\s*(.*?)```";
  private const int MaxLength = 1200;

  public static string? Parse(string? output)
  {
    if (string.IsNullOrWhiteSpace(output))
      return null;

    var matches = Regex.Matches(
      output,
      BlockPattern,
      RegexOptions.Singleline | RegexOptions.IgnoreCase,
      TimeSpan.FromSeconds(2));

    if (matches.Count == 0)
      return null;

    var content = matches[^1].Groups[1].Value.Trim();

    if (string.IsNullOrWhiteSpace(content))
      return null;

    return content.Length <= MaxLength ? content : content[..MaxLength].TrimEnd() + "…";
  }
}

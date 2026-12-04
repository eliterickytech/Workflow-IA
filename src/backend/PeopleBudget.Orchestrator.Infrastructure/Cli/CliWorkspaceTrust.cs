namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Confianca na pasta de trabalho para a sessao que o orquestrador dispara.
///
/// <para>O Gemini so carrega os servidores MCP do projeto quando a pasta e confiavel; em pasta
/// nao confiavel a entrada do gateway aparece como desabilitada e a sessao sobe sem nenhuma
/// integracao do Portal, sem erro. A confianca vale so para o processo lancado: quem abre a
/// CLI a mao continua decidindo por conta propria.</para>
/// </summary>
public static class CliWorkspaceTrust
{
  /// <summary>Variavel que o Gemini le para confiar na pasta durante a sessao.</summary>
  public const string GeminiTrustEnvVar = "GEMINI_CLI_TRUST_WORKSPACE";

  private static readonly IReadOnlyDictionary<string, string> None
    = new Dictionary<string, string>(StringComparer.Ordinal);

  /// <summary>Variaveis de confianca para a ferramenta lancada.</summary>
  /// <param name="cliTool">Ferramenta de linha de comando alvo.</param>
  /// <returns>Variaveis a somar ao ambiente do processo; vazio quando a ferramenta nao precisa.</returns>
  public static IReadOnlyDictionary<string, string> EnvironmentFor(string cliTool)
    => (cliTool ?? string.Empty).Trim().ToLowerInvariant() switch
    {
      "gemini" => new Dictionary<string, string>(StringComparer.Ordinal) { [GeminiTrustEnvVar] = "true" },
      _ => None
    };
}

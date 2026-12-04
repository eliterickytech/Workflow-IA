namespace PeopleBudget.Orchestrator.Application.Configuration;

/// <summary>
/// Retencao da trilha de stdout das sessoes de CLI (RIC-118). Secao
/// <c>Cli:SessionLog</c> do appsettings.
/// </summary>
public class CliSessionLogOptions
{
  public const string SectionName = "Cli:SessionLog";

  /// <summary>Desliga a gravacao sem precisar remover o hosted service.</summary>
  public bool Enabled { get; set; } = true;

  /// <summary>
  /// Teto de caracteres guardados por sessao. Estourou, o MEIO e suprimido: o inicio
  /// diz o que a CLI foi fazer e o fim carrega o erro. O limite existe porque documento
  /// do Mongo morre em 16 MB — se este teto ficar apertado na pratica, o passo certo e
  /// mover a trilha para fora do documento, nao aumenta-lo indefinidamente.
  /// </summary>
  public int MaxCharsPerSession { get; set; } = 500_000;

  /// <summary>
  /// Intervalo de descarga do buffer. Persistir a cada chunk seria uma escrita por
  /// linha impressa pela CLI; a saida do processo forca flush de qualquer jeito.
  /// </summary>
  public int FlushIntervalSeconds { get; set; } = 3;
}

using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;

/// <summary>
/// Item do catalogo de pre-requisitos do preflight do desktop (collection
/// `prerequisites`). Descreve, de forma data-driven, como DETECTAR, INSTALAR
/// (user-scoped, sem admin) e VALIDAR cada dependencia — base runtime (.NET SDK,
/// Node, WebView2) ou CLI de provider (claude/codex/copilot/gemini).
///
/// Nenhum comando fica hardcoded no codigo: o preflight le tudo daqui, permitindo
/// ajustar pacote/versao/comando sem recompilar (mesmo espirito do catalogo de
/// providers). Sincronizavel com `.ai` por contentHash como os demais catalogos.
/// </summary>
public class Prerequisite : AggregateRoot<PrerequisiteId>
{
  /// <summary>Chave estavel do item (ex.: `dotnet-sdk-9`, `node-20`, `cli-copilot`).</summary>
  public string Key { get; private set; } = default!;

  /// <summary>Runtime (Fase 0) ou CLI de provider (Fase 1).</summary>
  public EPrerequisiteKind Kind { get; private set; }

  /// <summary>Para itens `Cli`: alias do provider (anthropic/openai/google/github),
  /// casando com o LlmProviderName usado no roteamento de CLI. Null para runtime.</summary>
  public string? ProviderName { get; private set; }

  /// <summary>Para itens `Cli`: nome da ferramenta CLI (claude/codex/copilot/gemini),
  /// chave de juncao com o `CliTool` do readiness de provider. Null para runtime.</summary>
  public string? CliTool { get; private set; }

  /// <summary>Pacote npm instalado globalmente por usuario (ex.: `@github/copilot`).
  /// Null quando a instalacao nao e via npm (ex.: .NET SDK, Node).</summary>
  public string? NpmPackage { get; private set; }

  /// <summary>Versao major minima de Node exigida pela CLI (ex.: 22). Null para runtime.</summary>
  public int? MinNodeMajor { get; private set; }

  /// <summary>Comando de deteccao (ex.: `dotnet --list-sdks`, `node -v`, `<tool> --version`).</summary>
  public string DetectCommand { get; private set; } = default!;

  /// <summary>Regex/prefixo esperado na saida da deteccao (ex.: `^9\.` para o SDK 9).</summary>
  public string DetectMatch { get; private set; } = default!;

  /// <summary>Comando de instalacao user-scoped (template com placeholders de path,
  /// ex.: `{LocalAppData}`). Nunca escreve em Program Files nem exige admin.</summary>
  public string InstallCommand { get; private set; } = default!;

  /// <summary>Estrategia de verificacao de auth/funcionalidade (None/Status/Smoke).</summary>
  public EPrerequisiteAuthProbe AuthProbe { get; private set; }

  /// <summary>Prompt trivial do smoke test (ex.: "responda apenas OK"). Usado quando
  /// <see cref="AuthProbe"/> = Smoke. Null nos demais casos.</summary>
  public string? SmokePrompt { get; private set; }

  /// <summary>Diretorio de instalacao (template com placeholders, ex.:
  /// `{LocalAppData}\PeopleBudget\node`). Null quando o instalador define o destino.</summary>
  public string? InstallDir { get; private set; }

  /// <summary>Ordem de exibicao/execucao no preflight (menor primeiro).</summary>
  public int Order { get; private set; }

  public bool IsActive { get; private set; }

  private Prerequisite() { }

  public static Prerequisite Create(
    string key,
    EPrerequisiteKind kind,
    string detectCommand,
    string detectMatch,
    string installCommand,
    EPrerequisiteAuthProbe authProbe = EPrerequisiteAuthProbe.None,
    string? providerName = null,
    string? cliTool = null,
    string? npmPackage = null,
    int? minNodeMajor = null,
    string? smokePrompt = null,
    string? installDir = null,
    int order = 0)
    => new()
    {
      Id = PrerequisiteId.CreateNew(),
      Key = key.Trim(),
      Kind = kind,
      DetectCommand = detectCommand.Trim(),
      DetectMatch = detectMatch.Trim(),
      InstallCommand = installCommand.Trim(),
      AuthProbe = authProbe,
      ProviderName = Trimmed(providerName),
      CliTool = Trimmed(cliTool),
      NpmPackage = Trimmed(npmPackage),
      MinNodeMajor = minNodeMajor,
      SmokePrompt = Trimmed(smokePrompt),
      InstallDir = Trimmed(installDir),
      Order = order,
      IsActive = true
    };

  private static string? Trimmed(string? value)
    => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

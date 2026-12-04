using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Um item de catalogo em analise pelo sincronizador (RIC-63): os dois lados
/// (arquivo e DB) + o baseline (contentHash da proveniencia do ultimo sync).
/// Os hashes e a classificacao sao preenchidos pelo CatalogSyncService.
/// </summary>
public sealed class CatalogSyncItem
{
  /// <summary>Familia de catalogo (ex.: "skills").</summary>
  public required string Family { get; init; }

  /// <summary>Chave de identidade do item na familia (ex.: slug da skill).</summary>
  public required string Key { get; init; }

  /// <summary>Caminho relativo do arquivo fonte a partir da raiz do repo.</summary>
  public required string SourcePath { get; init; }

  /// <summary>Conteudo do arquivo .ai/ (null se o arquivo nao existe).</summary>
  public string? FileContent { get; init; }

  /// <summary>Conteudo equivalente no DB (null se o doc nao existe).</summary>
  public string? DbContent { get; init; }

  /// <summary>Hash do ultimo sync (proveniencia). Null = nunca sincronizado.</summary>
  public string? BaselineHash { get; init; }

  /// <summary>
  /// Texto que entra na comparacao do lado arquivo quando o item tem mais de um arquivo — a
  /// skill com anexos. Nulo = compara o proprio <see cref="FileContent"/>.
  ///
  /// <para>Existe porque a divergencia olhava so o arquivo principal: a skill do extrator do TDN
  /// ganhou o <c>template.md</c> no banco, o <c>SKILL.md</c> nao mudou, ela nunca contou como
  /// divergente e o anexo nunca desceu para o disco. O que se grava continua sendo o
  /// <see cref="DbContent"/>; a impressao so decide se ha o que gravar.</para>
  /// </summary>
  public string? FileFingerprint { get; init; }

  /// <summary>Equivalente de <see cref="FileFingerprint"/> do lado banco. Nulo = compara o
  /// proprio <see cref="DbContent"/>.</summary>
  public string? DbFingerprint { get; init; }

  public IReadOnlyList<string> AdditionalFilePaths { get; init; } = [];

  /// <summary>Texto do lado arquivo que entra na comparacao.</summary>
  public string? FileComparable => FileContent is null ? null : FileFingerprint ?? FileContent;

  /// <summary>Texto do lado banco que entra na comparacao.</summary>
  public string? DbComparable => DbContent is null ? null : DbFingerprint ?? DbContent;

  public string? FileHash { get; set; }
  public string? DbHash { get; set; }
  public ECatalogDriftKind Kind { get; set; }
}

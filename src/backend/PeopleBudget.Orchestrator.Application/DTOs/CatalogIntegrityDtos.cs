namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Uma referencia cruzada pendurada: uma FK que aponta para um alvo
/// que nao existe mais (ex.: agente que referencia uma skill/tool/subagente
/// removido).</summary>
public sealed record DanglingReferenceDto(
  string SourceType, string SourceId, string SourceName, string ReferenceKind, string TargetId);

/// <summary>Relatorio SOMENTE-LEITURA de integridade referencial dos catalogos:
/// FKs de agente -> skill / tool / subagente que apontam para alvos inexistentes.
/// Complementa o drift-status (conteudo arquivo-vs-DB) com a integridade dos
/// vinculos entre entidades. Nao altera nada — apenas reporta.</summary>
public sealed record CatalogIntegrityReportDto(
  int AgentsChecked, int DanglingCount, IReadOnlyList<DanglingReferenceDto> Dangling);

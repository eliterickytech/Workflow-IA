using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

/// <summary>
/// Proveniencia de sincronizacao de um item de catalogo (RIC-63): amarra o
/// documento do DB ao arquivo .ai/ correspondente e habilita a deteccao de
/// drift three-way por hash. Null enquanto o item nunca foi sincronizado.
/// </summary>
/// <param name="SourcePath">Caminho relativo do arquivo fonte a partir da raiz do
/// repo (ex.: ".ai/_shared/skills/jira-connector/SKILL.md").</param>
/// <param name="ContentHash">SHA-256 do conteudo canonico (UTF-8 sem BOM, EOL LF)
/// registrado no ultimo sync — a linha de base para o three-way.</param>
/// <param name="SyncedAt">Instante (UTC) do ultimo sync bem-sucedido deste item.</param>
/// <param name="Origin">Origem da ultima escrita conhecida.</param>
public record CatalogProvenance(
  string SourcePath,
  string ContentHash,
  DateTime SyncedAt,
  ECatalogOrigin Origin);

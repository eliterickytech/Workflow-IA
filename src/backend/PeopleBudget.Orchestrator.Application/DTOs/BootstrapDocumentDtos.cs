namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Documento de bootstrap renderizado de um projeto (RIC-280). <see cref="RenderedContent"/>
/// pode vir nulo em listagens que so precisam da versao e do hash.</summary>
public record BootstrapDocumentDto(
  string Id,
  string ProjectId,
  string FileName,
  string Version,
  string? ContentHash,
  string? RenderedContent,
  DateTime UpdatedAt);

/// <summary>Texto do modelo (com marcadores). <see cref="ProjectId"/> nulo = modelo compartilhado;
/// <see cref="IsOverride"/> diz se o projeto tem texto proprio ou segue o compartilhado.
/// <see cref="FileName"/> e o nome do modelo (<c>AGENTS.md</c> ou <c>PROJECT.md</c>);
/// <see cref="RequiredPlaceholders"/> e <see cref="ForbiddenPlaceholders"/> sao as regras do
/// modelo, para a tela validar o texto antes de salvar.</summary>
public record BootstrapTemplateDto(
  string? ProjectId,
  string FileName,
  string Template,
  bool IsOverride,
  DateTime UpdatedAt,
  IReadOnlyList<string> RequiredPlaceholders,
  IReadOnlyList<string> ForbiddenPlaceholders);

/// <summary>Resumo que o hook de sessao usa para comparar o arquivo local com o banco.</summary>
public record SessionContextBootstrapDto(
  string FileName,
  string Version,
  string? ContentHash);

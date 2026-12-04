using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.DTOs;

public record SkillDto(
  string Id,
  string Name,
  string? DisplayName,
  string Description,
  ESkillCategory Category,
  string? Content,
  bool IsActive,
  DateTime CreatedAt,
  string CreatedBy,
  DateTime UpdatedAt,
  List<SkillParameterDto> Parameters)
{
  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado.</summary>
  public Guid? ProjectId { get; init; }

  /// <summary>Requisitos de aplicabilidade (RIC-201): expressoes
  /// <c>namespace:valor</c>. Vazio = skill universal.</summary>
  public List<string> Requires { get; init; } = new();

  /// <summary>Arquivos auxiliares da pasta da skill (RIC-281), projetados ao lado do SKILL.md.</summary>
  public List<SkillAttachmentDto> Attachments { get; init; } = new();

  /// <summary>Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy).
  /// Carimbado pelas queries; o frontend liga/desliga Editar/Salvar por ele.</summary>
  public bool CanEdit { get; init; } = true;
}

public record SkillParameterDto(
  string Name,
  string Type,
  bool Required,
  string? DefaultValue,
  string? Description);

/// <summary>Anexo de skill (RIC-281): caminho relativo a pasta da skill e conteudo em texto.</summary>
public record SkillAttachmentDto(string Path, string Content);

public record CreateSkillRequest(
  string Name,
  string? DisplayName,
  string Description,
  ESkillCategory Category,
  string? Content,
  List<CreateSkillParameterRequest>? Parameters)
{
  /// <summary>Requisitos de aplicabilidade (RIC-201). Null/vazio = universal.</summary>
  public List<string>? Requires { get; init; }

  /// <summary>Projeto dono (RIC-281). Null = compartilhado. So o Administrador Global escolhe;
  /// o Administrador de Projeto cria sempre no projeto ativo.</summary>
  public Guid? ProjectId { get; init; }

  /// <summary>Arquivos auxiliares da pasta da skill (RIC-281).</summary>
  public List<SkillAttachmentDto>? Attachments { get; init; }
}

public record CreateSkillParameterRequest(
  string Name,
  string Type,
  bool Required,
  string? DefaultValue,
  string? Description);

public record UpdateSkillRequest(
  string Name,
  string? DisplayName,
  string Description,
  ESkillCategory Category,
  string? Content,
  bool IsActive = true,
  List<CreateSkillParameterRequest>? Parameters = null)
{
  /// <summary>Requisitos de aplicabilidade (RIC-201). Null preserva os atuais;
  /// lista vazia torna a skill universal.</summary>
  public List<string>? Requires { get; init; }

  /// <summary>Anexos (RIC-281). Null preserva os atuais; lista (mesmo vazia) substitui todos.</summary>
  public List<SkillAttachmentDto>? Attachments { get; init; }

  /// <summary>Quando true, move a skill para <see cref="ProjectId"/> (null = compartilhado).
  /// Apenas o Administrador Global. False ignora <see cref="ProjectId"/>.</summary>
  public bool ReassignProject { get; init; }

  /// <summary>Novo projeto dono, usado so com <see cref="ReassignProject"/>.</summary>
  public Guid? ProjectId { get; init; }
}

namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Quem e o usuario da sessao. Sem token e sem segredo: a identidade ja foi
/// provada pelo Bearer que trouxe a requisicao ate aqui.</summary>
public record SessionContextUserDto(
  string Id,
  string Email,
  string DisplayName,
  bool IsGlobalAdmin);

/// <summary>Equipe do usuario no projeto ativo.</summary>
public record SessionContextSquadDto(
  string Id,
  string Name,
  string Slug);

/// <summary>Projeto que o usuario pode acessar, com a funcao dele ali.
/// <see cref="IsActive"/> marca o projeto da sessao corrente (claim <c>projectId</c>
/// do JWT).</summary>
public record SessionContextProjectDto(
  string Id,
  string Name,
  string Slug,
  string Role,
  bool IsActive);

/// <summary>Subprojeto do projeto ativo somado ao caminho FISICO que o usuario cadastrou
/// nesta maquina. <see cref="Path"/> null = caminho ainda nao cadastrado em Configuracao
/// pessoal — o agente fica sabendo que o repositorio existe e que nao alcanca, em vez de
/// sair procurando em disco.</summary>
public record SessionContextSubProjectDto(
  string Id,
  string Name,
  string? DisplayName,
  string? StackKey,
  bool IsDefault,
  string? Path,
  bool IsKnowledgeBaseHub);

/// <summary>Workflow que o usuario pode escolher para a atividade. <see cref="IsShared"/>
/// distingue o catalogo compartilhado (<c>Workflow.ProjectId</c> null) do que pertence ao
/// projeto ativo.</summary>
public record SessionContextWorkflowDto(
  string Id,
  string Name,
  string Title,
  string? UseWhen,
  IReadOnlyList<string> Phases,
  bool IsShared);

/// <summary>
/// Contexto completo da sessao do usuario (RIC-236), servido em UMA chamada.
///
/// <para>Existe porque o bootstrap era estatico: a lista de produtos vivia hardcoded no
/// <c>AGENTS.md</c> e o catalogo de workflows chegava por uma chamada separada, sem recorte
/// por projeto. Cada informacao a mais custava um round-trip novo, e hook de SessionStart
/// nao tem esse orcamento — ele roda antes de tudo, em toda sessao.</para>
///
/// <para>Agregado de proposito: quem consome precisa das seis coisas juntas ou de nenhuma.
/// Meio contexto injetado e pior que contexto nenhum, porque o agente nao tem como saber o
/// que faltou e segue como se estivesse completo.</para>
/// </summary>
public record SessionContextDto(
  SessionContextUserDto User,
  IReadOnlyList<SessionContextSquadDto> Squads,
  IReadOnlyList<SessionContextProjectDto> Projects,
  SessionContextProjectDto? ActiveProject,
  IReadOnlyList<SessionContextSubProjectDto> SubProjects,
  IReadOnlyList<SessionContextWorkflowDto> Workflows,
  IReadOnlyList<SessionContextBootstrapDto>? BootstrapDocuments = null);

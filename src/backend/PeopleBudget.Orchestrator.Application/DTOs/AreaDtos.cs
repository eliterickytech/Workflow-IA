namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Contexto publico de uma Area (Project) resolvida pelo slug da URL —
/// usado para escopar a pagina de login/solicitacao. So e devolvido para areas
/// ativas; area inexistente ou inativa retorna 404 generico (anti-enumeracao).</summary>
public record AreaContextDto(
  string Id,
  string Name,
  string Slug,
  string Description);

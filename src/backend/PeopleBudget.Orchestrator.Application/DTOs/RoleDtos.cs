namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Funcao/papel do catalogo `roles` (Administrador, Desenvolvedor, Gestor, P.O).
/// <c>Profile</c> e o code canonico do perfil de RBAC associado (RIC-107) — null =
/// sem perfil (default-deny: piso minimo).</summary>
public record RoleDto(
  string Id,
  string Name,
  string Code,
  string? Description,
  string? Color,
  string? Icon,
  bool IsActive,
  DateTime CreatedAt,
  DateTime? UpdatedAt,
  string? Profile = null);

public record CreateRoleRequest(
  string Name,
  string? Description = null,
  string? Color = null,
  string? Icon = null,
  string? Profile = null);

/// <summary><c>Profile</c> e sempre aplicado (null limpa a associacao): a tela
/// Funcoes envia o valor do select em toda edicao (RIC-107).</summary>
public record UpdateRoleRequest(
  string? Name = null,
  string? Description = null,
  string? Color = null,
  string? Icon = null,
  bool? IsActive = null,
  string? Profile = null);

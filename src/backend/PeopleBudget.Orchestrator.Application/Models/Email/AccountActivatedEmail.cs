using PeopleBudget.Orchestrator.Application.Interfaces.Email;
namespace PeopleBudget.Orchestrator.Application.Models.Email;

/// <summary>Dados do e-mail "Conta ativada". <see cref="SetupToken"/> e o token
/// CRU; o servico monta o link de definicao de senha com a base URL configurada.</summary>
public record AccountActivatedEmail(
  string ToEmail,
  string Name,
  string RoleLabel,
  string SquadLabel,
  string ActivatedByLabel,
  string SetupToken,
  int ExpiryHours);

using PeopleBudget.Orchestrator.Application.Models.Email;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Email;

/// <summary>E-mails do ciclo de conta (ativacao / primeiro acesso). Renderiza o
/// template e delega o envio ao <see cref="IEmailSender"/>. Implementado na Infra.</summary>
public interface IAccountEmailService
{
  Task SendAccountActivatedAsync(AccountActivatedEmail model, CancellationToken ct = default);
}

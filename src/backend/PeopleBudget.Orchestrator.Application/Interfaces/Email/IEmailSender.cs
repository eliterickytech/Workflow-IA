using PeopleBudget.Orchestrator.Application.Models.Email;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Email;

/// <summary>Envio de e-mail transacional (SMTP). Implementado na Infra.</summary>
public interface IEmailSender
{
  Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

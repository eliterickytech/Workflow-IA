using PeopleBudget.Orchestrator.Application.Interfaces.Email;
namespace PeopleBudget.Orchestrator.Application.Models.Email;

/// <summary>Mensagem HTML simples. O remetente (From) vem da configuracao.</summary>
public record EmailMessage(
  string ToEmail,
  string? ToName,
  string Subject,
  string HtmlBody);

using PeopleBudget.Orchestrator.Application.Models.Email;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Email;

/// <summary>Fila de saida de e-mails. O produtor (renderizacao, na request) enfileira
/// a mensagem ja pronta; um consumidor em background entrega via <see cref="IEmailSender"/>
/// com retry. Desacopla a request do transporte: a resposta nao espera o SMTP e uma
/// falha do provedor nao derruba a requisicao. Implementada na Infra.</summary>
public interface IEmailQueue
{
  /// <summary>Enfileira uma mensagem para entrega assincrona. Retorna assim que a
  /// mensagem entra na fila (pode aguardar brevemente se a fila estiver cheia).</summary>
  ValueTask EnqueueAsync(EmailMessage message, CancellationToken ct = default);
}

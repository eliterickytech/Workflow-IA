using PeopleBudget.Orchestrator.Infrastructure.Configuration;
namespace PeopleBudget.Orchestrator.Infrastructure.Email;

/// <summary>Chaves dos provedores de envio registrados no container (keyed DI). O
/// provedor efetivo e escolhido em runtime por <see cref="EmailOptions.Provider"/>.
/// Um provedor que fala SMTP (Brevo, Gmail, TOTVS) reusa <see cref="Smtp"/> sem classe
/// nova — basta config. Um provedor com API HTTP propria ganha uma chave e um adapter,
/// ambos isolados atras de <c>IEmailSender</c>.</summary>
public static class EmailProviders
{
  /// <summary>Transporte SMTP generico. Serve qualquer relay (Brevo/Gmail/TOTVS);
  /// trocar de provedor e so mudar host/porta/credenciais na config.</summary>
  public const string Smtp = "smtp";
}

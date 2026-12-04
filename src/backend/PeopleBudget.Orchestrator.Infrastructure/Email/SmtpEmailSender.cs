using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
namespace PeopleBudget.Orchestrator.Infrastructure.Email;

/// <summary>Envio via SMTP (System.Net.Mail). Serve qualquer relay transacional
/// (Brevo/Gmail/TOTVS). Se nao configurado, vira no-op logado — o fluxo de ativacao
/// continua sem quebrar.</summary>
public class SmtpEmailSender : IEmailSender
{
  private readonly EmailOptions _options;
  private readonly ILogger<SmtpEmailSender> _logger;

  public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
  {
    _options = options.Value;
    _logger = logger;
  }

  public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
  {
    if (!_options.Enabled)
    {
      _logger.LogWarning(
        "SMTP nao configurado (Email:SmtpHost vazio). E-mail para {To} NAO enviado (assunto: {Subject}).",
        message.ToEmail, message.Subject);
      return;
    }

    var from = string.IsNullOrWhiteSpace(_options.FromAddress) ? _options.SmtpUser : _options.FromAddress;

    using var mail = new MailMessage
    {
      From = new MailAddress(from, _options.FromName),
      Subject = message.Subject,
      Body = message.HtmlBody,
      IsBodyHtml = true,
    };
    mail.To.Add(new MailAddress(message.ToEmail, message.ToName ?? string.Empty));

    using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
    {
      EnableSsl = _options.UseStartTls,
      DeliveryMethod = SmtpDeliveryMethod.Network,
      Credentials = new NetworkCredential(_options.SmtpUser, _options.SmtpPassword),
    };

    _logger.LogInformation(
      "Enviando e-mail '{Subject}' para {To} via {Host}:{Port}.",
      message.Subject, message.ToEmail, _options.SmtpHost, _options.SmtpPort);

    await client.SendMailAsync(mail, ct);
  }
}

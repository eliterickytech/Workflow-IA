using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Email;

// Cobre o ramo no-op do SmtpEmailSender (SmtpHost vazio -> nao envia, apenas loga).
// O ramo de envio real depende de um servidor SMTP acessivel (System.Net.Mail
// abre socket) e nao e coberto por teste unitario.
public class SmtpEmailSenderTests
{
  private static SmtpEmailSender Build(EmailOptions options)
    => new(Options.Create(options), Substitute.For<ILogger<SmtpEmailSender>>());

  [Fact]
  public async Task Send_WhenSmtpHostEmpty_IsNoOpAndDoesNotThrow()
  {
    // EmailOptions.Enabled = false quando SmtpHost esta vazio: caminho de no-op.
    var sut = Build(new EmailOptions { SmtpHost = "" });

    var message = new EmailMessage("dest@totvs.com.br", "Destinatario", "Assunto", "<b>ola</b>");

    // Nao deve lancar nem tentar conexao SMTP.
    await sut.SendAsync(message);
  }

  [Fact]
  public async Task Send_WhenSmtpHostWhitespace_IsNoOp()
  {
    var sut = Build(new EmailOptions { SmtpHost = "   " });

    await sut.SendAsync(new EmailMessage("dest@totvs.com.br", null, "Assunto", "corpo"));
  }
}

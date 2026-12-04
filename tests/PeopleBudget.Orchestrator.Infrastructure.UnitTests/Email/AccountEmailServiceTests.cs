using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Email;

// Cobre a renderizacao do template "Conta ativada" (EmbeddedResource da Infra)
// e o enfileiramento via IEmailQueue: montagem do link de senha (base trim + token
// escapado), HTML-encode dos labels e a mensagem final (destinatario/assunto).
public class AccountEmailServiceTests
{
  private readonly IEmailQueue _queue = Substitute.For<IEmailQueue>();

  private AccountEmailService Build(string baseUrl)
    => new(_queue, Options.Create(new EmailOptions { PublicBaseUrl = baseUrl }));

  private void CaptureEnqueued(Action<EmailMessage> onEnqueued)
    => _queue.When(q => q.EnqueueAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>()))
             .Do(ci => onEnqueued(ci.Arg<EmailMessage>()));

  private static AccountActivatedEmail Model() => new(
    ToEmail: "dev@totvs.com.br",
    Name: "Ana & Bob",
    RoleLabel: "Administrador",
    SquadLabel: "Squad Orcamento",
    ActivatedByLabel: "Ricardo",
    SetupToken: "tok/en=123",
    ExpiryHours: 48);

  [Fact]
  public async Task Send_EnqueuesMessageToRecipientWithSubject()
  {
    EmailMessage? sent = null;
    CaptureEnqueued(m => sent = m);

    await Build("http://localhost:5173").SendAccountActivatedAsync(Model());

    Assert.NotNull(sent);
    Assert.Equal("dev@totvs.com.br", sent!.ToEmail);
    Assert.Equal("Ana & Bob", sent.ToName);
    Assert.Contains("Sua conta foi ativada", sent.Subject);
    Assert.Contains("defina sua senha", sent.Subject);
  }

  [Fact]
  public async Task Send_BuildsSetupUrl_TrimmingBaseAndEscapingToken()
  {
    EmailMessage? sent = null;
    CaptureEnqueued(m => sent = m);

    // Base com barra final deve ser aparada; token com '/' e '=' deve ser escapado.
    await Build("http://localhost:5173/").SendAccountActivatedAsync(Model());

    Assert.Contains("http://localhost:5173/definir-senha?token=tok%2Fen%3D123", sent!.HtmlBody);
    Assert.DoesNotContain("{{SetupUrl}}", sent.HtmlBody);
  }

  [Fact]
  public async Task Send_HtmlEncodesLabels()
  {
    EmailMessage? sent = null;
    CaptureEnqueued(m => sent = m);

    await Build("http://localhost:5173").SendAccountActivatedAsync(Model());

    // "Ana & Bob" deve aparecer HTML-encodado no corpo.
    Assert.Contains("Ana &amp; Bob", sent!.HtmlBody);
    // Horas de expiracao interpoladas.
    Assert.Contains("48", sent.HtmlBody);
    // Placeholders resolvidos.
    Assert.DoesNotContain("{{Name}}", sent.HtmlBody);
    Assert.DoesNotContain("{{ExpiryHours}}", sent.HtmlBody);
  }

  [Fact]
  public async Task Send_EnqueuesOnce()
  {
    await Build("http://localhost:5173").SendAccountActivatedAsync(Model());

    await _queue.Received(1).EnqueueAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
  }
}

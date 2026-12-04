using System.Net;
using System.Reflection;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
namespace PeopleBudget.Orchestrator.Infrastructure.Email;

/// <summary>Renderiza o template "Conta ativada" (EmbeddedResource) e enfileira o envio
/// via <see cref="IEmailQueue"/>. Monta o link de definicao de senha com a base URL
/// configurada + o token cru. A entrega efetiva (transporte + retry) fica a cargo do
/// <see cref="EmailDispatcherHostedService"/>, fora da request.</summary>
public class AccountEmailService : IAccountEmailService
{
  private readonly IEmailQueue _queue;
  private readonly EmailOptions _options;
  private static string? _templateCache;

  public AccountEmailService(IEmailQueue queue, IOptions<EmailOptions> options)
  {
    _queue = queue;
    _options = options.Value;
  }

  public async Task SendAccountActivatedAsync(AccountActivatedEmail model, CancellationToken ct = default)
  {
    var baseUrl = _options.PublicBaseUrl.TrimEnd('/');
    var setupUrl = $"{baseUrl}/definir-senha?token={Uri.EscapeDataString(model.SetupToken)}";

    var html = LoadTemplate()
      .Replace("{{Name}}", WebUtility.HtmlEncode(model.Name))
      .Replace("{{Email}}", WebUtility.HtmlEncode(model.ToEmail))
      .Replace("{{RoleLabel}}", WebUtility.HtmlEncode(model.RoleLabel))
      .Replace("{{SquadLabel}}", WebUtility.HtmlEncode(model.SquadLabel))
      .Replace("{{ActivatedByLabel}}", WebUtility.HtmlEncode(model.ActivatedByLabel))
      .Replace("{{SetupUrl}}", setupUrl)
      .Replace("{{ExpiryHours}}", model.ExpiryHours.ToString());

    await _queue.EnqueueAsync(
      new EmailMessage(model.ToEmail, model.Name, "Sua conta foi ativada — defina sua senha", html), ct);
  }

  private static string LoadTemplate()
  {
    if (_templateCache != null) return _templateCache;
    var asm = Assembly.GetExecutingAssembly();
    var name = asm.GetManifestResourceNames()
      .FirstOrDefault(n => n.EndsWith("account-activated.html", StringComparison.OrdinalIgnoreCase))
      ?? throw new InvalidOperationException(
        "Template 'account-activated.html' nao encontrado como EmbeddedResource.");
    using var stream = asm.GetManifestResourceStream(name)!;
    using var reader = new StreamReader(stream);
    _templateCache = reader.ReadToEnd();
    return _templateCache;
  }
}

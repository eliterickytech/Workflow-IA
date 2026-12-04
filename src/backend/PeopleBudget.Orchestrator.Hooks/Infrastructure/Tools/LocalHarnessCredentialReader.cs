using System.Security.Cryptography;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

public sealed class LocalHarnessCredentialReader(
  string apiUrl, string slug) : IUserSessionReader
{
  public string? GetValidToken()
    => Resolve().Session is { IsValid: true } session ? session.Token : null;

  public UserSessionResolution Resolve()
  {
    try
    {
      if (string.IsNullOrWhiteSpace(slug))
        return new(null, "Projeto do harness indefinido. Selecione o projeto no Portal.");

      var login = HarnessCredentialFile.Read(HarnessCredentialFile.PathFor(apiUrl, slug));
      if (login is null)
        return new(null, "Sem credencial local do harness. Entre no Portal e sincronize o ambiente.");

      var path = HarnessCredentialFile.PathFor(apiUrl, slug, login);
      if (HarnessCredentialFile.Read(path) is not { } ciphertext)
        return new(null, "Sem credencial local do harness. Entre no Portal e sincronize o ambiente.");

      var scope = HarnessCredentialFile.Scope(apiUrl, slug, login);
      var token = HarnessCredentialProtection.Unprotect(ciphertext, scope);
      return new(new UserSession(Guid.Empty, token, null, login, path), "Credencial local do harness.");
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or FormatException)
    {
      return new(null, "Credencial local do harness indisponivel. Entre no Portal e sincronize o ambiente.");
    }
  }
}

using Microsoft.AspNetCore.DataProtection;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
namespace PeopleBudget.Orchestrator.Infrastructure.Security;

/// <summary>
/// Implementacao de <see cref="ISecretProtector"/> sobre ASP.NET Core Data
/// Protection. O key ring e persistido em disco (ver registro no Program.cs da
/// API); um proposito ("purpose") dedicado isola estes segredos de outros usos.
/// </summary>
public sealed class DataProtectionSecretProtector : ISecretProtector
{
  private const string Purpose = "peoplebudget.orchestrator.user-secrets.v1";

  private readonly IDataProtector _protector;

  public DataProtectionSecretProtector(IDataProtectionProvider provider)
  {
    _protector = provider.CreateProtector(Purpose);
  }

  public string Protect(string plaintext) => _protector.Protect(plaintext);

  public string Unprotect(string ciphertext) => _protector.Unprotect(ciphertext);
}

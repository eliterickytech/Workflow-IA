using Microsoft.AspNetCore.Identity;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;

namespace PeopleBudget.Orchestrator.Infrastructure.Auth;

/// <summary>
/// Implementacao de IPasswordHasher usando o PasswordHasher do ASP.NET Core
/// Identity: PBKDF2 + HMAC-SHA256, 100.000 iteracoes, salt 128 bits gerado
/// por RandomNumberGenerator, formato versionado (permite trocar algoritmo
/// no futuro sem invalidar hashes existentes).
///
/// IMPORTANTE: nome legado da classe (BCryptPasswordHasher) eh mantido por
/// compatibilidade com o registro existente no container DI. A implementacao
/// real eh PBKDF2 do Identity, NAO BCrypt.
///
/// Hashes gerados pela versao anterior (SHA256 puro sem salt) nao sao
/// compativeis e precisarao ser regenerados via migration de seed de user.
/// </summary>
public class BCryptPasswordHasher : IPasswordHasher
{
  private readonly PasswordHasher<User> _hasher = new();

  private static readonly User SentinelUser = User.CreateLocal(
    email: "sentinel@internal",
    displayName: "sentinel",
    passwordHash: "_");

  public string Hash(string password)
  {
    if (string.IsNullOrEmpty(password))
      throw new ArgumentException("Password cannot be empty.", nameof(password));
    return _hasher.HashPassword(SentinelUser, password);
  }

  public bool Verify(string password, string hash)
  {
    if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
      return false;

    var result = _hasher.VerifyHashedPassword(SentinelUser, hash, password);
    return result == PasswordVerificationResult.Success
        || result == PasswordVerificationResult.SuccessRehashNeeded;
  }
}

using System.Security.Cryptography;
using System.Text;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>Geracao/hash do token de primeiro acesso. O token CRU viaja no link
/// do e-mail; o banco guarda apenas o hash SHA-256 (nao reversivel).</summary>
internal static class PasswordSetupToken
{
  public static string Generate()
    => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

  public static string Hash(string token)
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}

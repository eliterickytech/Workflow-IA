using System.Security.Cryptography;
using System.Text;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>Hash do token do harness em claro (RIC-277): o que o vinculo guarda para a API saber se o
/// token apresentado ainda e o vigente. SHA-256 em hex minusculo.</summary>
public static class HarnessTokenHash
{
  /// <summary>SHA-256 (hex) do token.</summary>
  /// <param name="rawToken">JWT em claro.</param>
  public static string Of(string rawToken)
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();
}

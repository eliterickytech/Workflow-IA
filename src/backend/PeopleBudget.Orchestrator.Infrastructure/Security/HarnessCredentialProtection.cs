using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace PeopleBudget.Orchestrator.Shared.Auth;

internal static class HarnessCredentialProtection
{
  public static string Protect(string token, byte[] scope)
  {
    if (!OperatingSystem.IsWindows())
      return UnixProtector(scope).Protect(token);

    var raw = Encoding.UTF8.GetBytes(token);
    try
    {
      return Convert.ToBase64String(ProtectedData.Protect(raw, scope, DataProtectionScope.CurrentUser));
    }
    finally
    {
      CryptographicOperations.ZeroMemory(raw);
    }
  }

  public static string Unprotect(string ciphertext, byte[] scope)
  {
    if (!OperatingSystem.IsWindows())
      return UnixProtector(scope).Unprotect(ciphertext);

    var raw = ProtectedData.Unprotect(Convert.FromBase64String(ciphertext), scope, DataProtectionScope.CurrentUser);
    try
    {
      return Encoding.UTF8.GetString(raw);
    }
    finally
    {
      CryptographicOperations.ZeroMemory(raw);
    }
  }

  [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
  private static IDataProtector UnixProtector(byte[] scope)
  {
    var directory = Path.Combine(HarnessCredentialFile.Root, "keys");
    const UnixFileMode ownerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    var keys = Directory.CreateDirectory(directory, ownerOnly);
    File.SetUnixFileMode(directory, ownerOnly);
    return DataProtectionProvider.Create(keys, config => config.SetApplicationName("PeopleBudget.Harness"))
      .CreateProtector(Convert.ToBase64String(scope));
  }
}

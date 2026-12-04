using System.Security.Cryptography;
using System.Text;

namespace PeopleBudget.Orchestrator.Shared.Auth;

/// <summary>Armazenamento da credencial ativa por URL da API e projeto, fora do workspace.</summary>
public static class HarnessCredentialFile
{
  public static string Root => Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "PeopleBudget", "Orchestrator", "credentials");

  public static string PathFor(string apiUrl, string projectSlug, string? login = null)
  {
    var scope = Scope(apiUrl, projectSlug, login);
    var name = Convert.ToHexString(SHA256.HashData(scope));
    return Path.Combine(Root, name + (login is null ? ".active" : ".credential"));
  }

  public static byte[] Scope(string apiUrl, string projectSlug, string? login = null)
  {
    var api = new Uri(apiUrl, UriKind.Absolute);
    return Encoding.UTF8.GetBytes($"{api.GetLeftPart(UriPartial.Path).TrimEnd('/')}\n{projectSlug.Trim().ToLowerInvariant()}\n{login?.Trim().ToLowerInvariant()}");
  }

  public static string? Read(string path)
  {
    try
    {
      using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
      using var reader = new StreamReader(stream);
      var value = reader.ReadToEnd();
      return !string.IsNullOrWhiteSpace(value) && !value.Contains('\n') && !value.Contains('\r')
        ? value
        : throw new InvalidDataException("Credencial local invalida.");
    }
    catch (FileNotFoundException) { return null; }
    catch (DirectoryNotFoundException) { return null; }
  }

  public static async Task WriteAsync(string path, string content, CancellationToken ct)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
    try
    {
      await File.WriteAllTextAsync(temporaryPath, content, ct);
      if (!OperatingSystem.IsWindows())
        File.SetUnixFileMode(temporaryPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
      File.Move(temporaryPath, path, overwrite: true);
    }
    finally
    {
      File.Delete(temporaryPath);
    }
  }
}

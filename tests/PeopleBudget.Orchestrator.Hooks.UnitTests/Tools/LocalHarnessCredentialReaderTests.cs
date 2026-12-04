using System.Security.Cryptography;
using System.Text;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

public class LocalHarnessCredentialReaderTests
{
  [Fact]
  public async Task ReadsWindowsCredentialOnlyForItsApiAndProject()
  {
    if (!OperatingSystem.IsWindows()) return;

    var api = $"http://localhost:6678/{Guid.NewGuid():N}";
    const string slug = "workflowai";
    const string login = "tester@example.test";
    const string token = "fixture-token";
    var pointer = HarnessCredentialFile.PathFor(api, slug);
    var path = HarnessCredentialFile.PathFor(api, slug, login);
    var ciphertext = ProtectedData.Protect(Encoding.UTF8.GetBytes(token),
      HarnessCredentialFile.Scope(api, slug, login), DataProtectionScope.CurrentUser);

    try
    {
      await HarnessCredentialFile.WriteAsync(path, Convert.ToBase64String(ciphertext), CancellationToken.None);
      await HarnessCredentialFile.WriteAsync(pointer, login, CancellationToken.None);

      Assert.Equal(token, new LocalHarnessCredentialReader(api, slug).GetValidToken());
      Assert.Null(new LocalHarnessCredentialReader(api + "/other", slug).GetValidToken());
      Assert.Null(new LocalHarnessCredentialReader(api, "other-project").GetValidToken());
    }
    finally
    {
      File.Delete(path);
      File.Delete(pointer);
    }
  }
}

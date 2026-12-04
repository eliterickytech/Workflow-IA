using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Shared.Auth;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

public class HarnessTokenFileTests
{
  [Fact]
  public async Task ProvisionaNoPerfilERevogaSomenteAContaSolicitada()
  {
    var project = ProjectAggregate.Create("Folha", "folha", "d", Guid.NewGuid());
    const string login = "user-a@example.test";
    const string other = "user-b@example.test";
    var api = $"http://localhost:6678/{Guid.NewGuid():N}";
    var pointer = HarnessCredentialFile.PathFor(api, project.Slug);
    var path = HarnessCredentialFile.PathFor(api, project.Slug, login);
    var otherPath = HarnessCredentialFile.PathFor(api, project.Slug, other);
    var projects = Substitute.For<IProjectRepository>();
    projects.GetByIdAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
    var protector = Substitute.For<ISecretProtector>();
    protector.Unprotect("protected-token").Returns("raw-test-token");
    var host = Substitute.For<IHostEnvironment>();
    host.EnvironmentName.Returns(Environments.Development);
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(
      new Dictionary<string, string?> { ["PEOPLEBUDGET_BASE_URL"] = api }).Build();
    var store = new HarnessTokenFile(projects, protector, configuration, host);
    try
    {
      Assert.Equal(path, await store.WriteAsync(project.Id.Value, login, "protected-token"));
      Assert.Equal(login, HarnessCredentialFile.Read(pointer));
      var ciphertext = Assert.IsType<string>(HarnessCredentialFile.Read(path));
      Assert.NotEqual("raw-test-token", ciphertext);
      if (OperatingSystem.IsWindows())
      {
        var raw = ProtectedData.Unprotect(Convert.FromBase64String(ciphertext),
          HarnessCredentialFile.Scope(api, project.Slug, login), DataProtectionScope.CurrentUser);
        Assert.Equal("raw-test-token", Encoding.UTF8.GetString(raw));
      }

      await store.WriteAsync(project.Id.Value, other, "protected-token");
      await store.RemoveAsync(project.Id.Value, login);
      Assert.Null(HarnessCredentialFile.Read(path));
      Assert.Equal(other, HarnessCredentialFile.Read(pointer));
      Assert.NotNull(HarnessCredentialFile.Read(otherPath));
    }
    finally
    {
      File.Delete(path);
      File.Delete(otherPath);
      File.Delete(pointer);
    }
  }
}

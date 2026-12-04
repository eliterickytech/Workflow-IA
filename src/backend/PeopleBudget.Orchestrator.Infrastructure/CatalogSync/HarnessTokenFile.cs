using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.Application.Interfaces.Materialization;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

public sealed class HarnessTokenFile(
  IProjectRepository projects,
  ISecretProtector protector,
  IConfiguration configuration,
  IHostEnvironment host) : IHarnessTokenFile
{
  private string ApiUrl => configuration["PEOPLEBUDGET_BASE_URL"]
    ?? configuration["Cli:ApiBaseUrl"] ?? "http://localhost:6678";
  private bool ProvisionLocally =>
    configuration.GetValue<bool?>("HarnessCredentials:ProvisionLocally") ?? host.IsDevelopment();

  public async Task<string?> WriteAsync(Guid projectId, string login, string protectedToken, CancellationToken ct = default)
  {
    if (!ProvisionLocally) return null;

    var project = await projects.GetByIdAsync(new ProjectId(projectId), ct);
    if (string.IsNullOrWhiteSpace(project?.Slug))
      return null;

    var apiUrl = ApiUrl;
    var path = HarnessCredentialFile.PathFor(apiUrl, project.Slug, login);
    var scope = HarnessCredentialFile.Scope(apiUrl, project.Slug, login);
    var ciphertext = HarnessCredentialProtection.Protect(protector.Unprotect(protectedToken), scope);

    await HarnessCredentialFile.WriteAsync(path, ciphertext, ct);
    await HarnessCredentialFile.WriteAsync(HarnessCredentialFile.PathFor(apiUrl, project.Slug), login, ct);
    return path;
  }

  public async Task<string?> RemoveAsync(Guid projectId, string login, CancellationToken ct = default)
  {
    if (!ProvisionLocally) return null;

    var project = await projects.GetByIdAsync(new ProjectId(projectId), ct);
    if (string.IsNullOrWhiteSpace(project?.Slug))
      return null;

    var path = HarnessCredentialFile.PathFor(ApiUrl, project.Slug, login);
    if (File.Exists(path))
      File.Delete(path);

    return path;
  }
}

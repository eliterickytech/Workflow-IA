using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

public sealed class UserHarnessProfileRunner(
  IConfiguration configuration,
  IHostEnvironment host,
  IProjectRepository projects,
  IUserRepository users,
  IPromptTemplateRepository templates,
  ISkillRepository skills) : ISyncProcessRunner
{
  public string Key => EnvironmentSyncCatalog.McpConfig;

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    if (!(configuration.GetValue<bool?>("HarnessProfile:InstallLocally") ?? host.IsDevelopment()))
      return new(ESyncStatus.Skipped, null, [], "A instalacao do harness requer a API local do usuario.");

    var projectId = new ProjectId(ctx.ProjectId);
    var project = await projects.GetByIdAsync(projectId, ct);
    var user = await users.GetByIdAsync(new UserId(ctx.UserId), ct);
    var paths = user?.MembershipByProject(projectId)?.SubProjectPaths;
    var centralizer = paths?.FirstOrDefault(path => path.IsActive && path.IsDefaultForAI)?.Path;
    if (centralizer is null && project?.DefaultSubProject is { } defaultProject)
      centralizer = paths?.FirstOrDefault(path => path.IsActive && path.SubProjectId == defaultProject.Id)?.Path;
    if (project is null || string.IsNullOrWhiteSpace(centralizer)
        || !Path.IsPathFullyQualified(centralizer) || !File.Exists(Path.Combine(centralizer, "AGENTS.md")))
      return new(ESyncStatus.Failed, null, [], "Cadastre o centralizador de IA com AGENTS.md em Configuracao pessoal.");

    var url = configuration["Mcp:GatewayUrl"];
    if (string.IsNullOrWhiteSpace(url))
      url = (configuration["PEOPLEBUDGET_BASE_URL"] ?? configuration["Cli:ApiBaseUrl"] ?? "http://localhost:6678")
        .TrimEnd('/') + "/mcp";
    if (!Uri.TryCreate(url, UriKind.Absolute, out var gateway) || gateway.Scheme is not ("http" or "https")
        || gateway.UserInfo.Length > 0 || gateway.Query.Length > 0 || gateway.Fragment.Length > 0
        || !gateway.AbsolutePath.TrimEnd('/').EndsWith("/mcp", StringComparison.Ordinal))
      return new(ESyncStatus.Failed, null, [], "O endereco configurado para o gateway MCP e invalido.");

    var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    var code = OperatingSystem.IsMacOS()
      ? Path.Combine(home, "Library", "Application Support", "Code", "User")
      : Path.Combine(appData, "Code", "User");
    var catalog = await UserHarnessCatalog.LoadAsync(templates, ct);
    if (catalog is null)
      return new(ESyncStatus.Failed, null, [], "Catalogo do perfil global ausente. Aplique a migracao M108.");

    var files = catalog.Files().ToDictionary(file => file.Key, file => file.Value, StringComparer.OrdinalIgnoreCase);
    var applicableSkills = await HarnessSkills.ApplicableSkillsAsync(skills, ctx, ct);
    foreach (var dir in HarnessSkills.HarnessDirectories(ctx))
    foreach (var skill in applicableSkills)
    {
      files[$"{dir}/{skill.Name}/SKILL.md"] = skill.Content!;
      foreach (var attachment in skill.Attachments)
        files[$"{dir}/{skill.Name}/{attachment.Path}"] = attachment.Content;
    }
    var installer = new UserHarnessInstaller(home, code, Environment.GetEnvironmentVariable);
    var workspaceFolders = paths?.Where(path => path.IsActive)
      .Select(path => (project.SubProjects.FirstOrDefault(subproject => subproject.Id == path.SubProjectId)?.Name
        ?? Path.GetFileName(path.Path), path.Path))
      .ToList();
    var backups = await installer.InstallAsync(new(centralizer, project.Slug, gateway.AbsoluteUri),
      Path.Combine(ctx.RepoRoot, ".ai", "hooks", "bin"), catalog, files, ct, ctx.RepoRoot, ctx.ReportAsync, workspaceFolders);
    await installer.RemoveWorkspaceMcpAsync(ctx.RepoRoot, gateway.AbsoluteUri, ct);
    var message = backups.Count == 0 ? null : "Backup antes da substituicao em " + string.Join(", ", backups);
    return new(ESyncStatus.Completed, null, [], message);
  }
}

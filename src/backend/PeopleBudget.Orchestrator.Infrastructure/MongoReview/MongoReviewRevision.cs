using System.Diagnostics;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.Git;

namespace PeopleBudget.Orchestrator.Infrastructure.MongoReview;

public sealed class MongoReviewRevision(IWorkflowExecutionRepository executions,
  ISubProjectRepository subProjects, IUserRepository users) : IMongoReviewRevision
{
  public async Task<string> ReadAsync(Guid executionId, string repository, CancellationToken ct)
  {
    var path = await ResolvePathAsync(executionId, repository, ct);
    if (path is null) return Retroactive(executionId, repository);
    var execution = await executions.GetByIdAsync(executionId, ct) ?? throw new ArgumentException("Execucao nao encontrada.");
    var branch = (await Git(path, ct, "symbolic-ref", "--short", "HEAD")).Trim();
    if (branch != execution.Issue) throw new ArgumentException("A branch atual deve ser a ISSUE da execucao.");
    var head = await Git(path, ct, "rev-parse", "HEAD");
    var index = await Git(path, ct, "ls-files", "--stage", "-z");
    var remote = await Git(path, ct, "remote", "get-url", "origin");
    return MongoReviewFingerprint.Compute(head, branch, index, remote);
  }

  public async Task<MongoReviewScope?> ScopeAsync(Guid executionId, string repository, CancellationToken ct)
  {
    var path = await ResolvePathAsync(executionId, repository, ct);
    if (path is null) return null;
    var names = await Git(path, ct, "diff", "--cached", "--name-only", "-z", "--no-renames");
    var required = new List<string>();
    foreach (var file in names.Split('\0', StringSplitOptions.RemoveEmptyEntries).Where(MongoChangeScope.IsCandidate))
    {
      var before = await ReadVersionAsync(path, "HEAD:" + file, ct);
      var after = await ReadVersionAsync(path, ":" + file, ct);
      if (before is null && after is null) throw new ArgumentException("Nao foi possivel ler o diff preparado para determinar a aplicabilidade MongoDB.");
      if (MongoChangeScope.RequiresReview(file, before, after)) required.Add(file);
    }
    return new(required.Count > 0, required);
  }

  private static async Task<string?> ReadVersionAsync(string path, string version, CancellationToken ct)
  {
    try { return await Git(path, ct, "show", version); }
    catch (ArgumentException) { return null; }
  }

  private async Task<string?> ResolvePathAsync(Guid executionId, string repository, CancellationToken ct)
  {
    var execution = await executions.GetByIdAsync(executionId, ct)
      ?? throw new ArgumentException("Execucao nao encontrada.");
    var sub = (await subProjects.GetAllAsync(ct)).SingleOrDefault(s => s.ProjectId?.Value == execution.ProjectId
      && (MongoReviewRepository.Key(s.RepoPath, s.Name) == repository || s.RepoPath == repository || s.Name == repository));
    if (sub is null) throw new ArgumentException("Repositorio nao cadastrado no projeto da execucao.");
    if (execution.IsInTerminalState) return null;
    if (!Guid.TryParse(execution.OwnerUserId, out var owner)) throw new ArgumentException("Execucao sem usuario.");
    var user = await users.GetByIdAsync(new UserId(owner), ct);
    var path = user?.Projects.Where(p => p.ProjectId.Value == execution.ProjectId)
      .SelectMany(p => p.SubProjectPaths).FirstOrDefault(p => p.IsActive && p.SubProjectId == sub.Id)?.Path;
    if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Cadastre o caminho local do repositorio no Portal.");
    if (execution.Workspace is { RepositoryPath.Length: > 0 } workspace && Directory.Exists(workspace.RepositoryPath))
    {
      var configuredRemote = await Git(path, ct, "remote", "get-url", "origin");
      var workspaceRemote = await Git(workspace.RepositoryPath, ct, "remote", "get-url", "origin");
      if (configuredRemote.Trim() == workspaceRemote.Trim()) path = workspace.RepositoryPath;
    }
    return path;
  }

  /// <summary>
  /// Revisao retroativa de execucao encerrada (entregue, cancelada ou falha): nao ha index a proteger
  /// nem commit pendente, e o clone de quem executou pode estar em outra maquina. A identidade fica
  /// fixa por execucao e repositorio, entao abrir e submeter a revisao continuam coerentes.
  /// </summary>
  private static string Retroactive(Guid executionId, string repository) => $"retroactive:{executionId:N}:{repository}";

  private static async Task<string> Git(string path, CancellationToken ct, params string[] arguments)
  {
    var info = new ProcessStartInfo("git") { WorkingDirectory = path, RedirectStandardOutput = true,
      RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
    foreach (var argument in arguments) info.ArgumentList.Add(argument);
    using var process = Process.Start(info) ?? throw new InvalidOperationException("Git indisponivel.");
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(20));
    var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
    var error = process.StandardError.ReadToEndAsync(timeout.Token);
    try { await process.WaitForExitAsync(timeout.Token); }
    catch { if (!process.HasExited) process.Kill(true); throw; }
    await error;
    if (process.ExitCode != 0) throw new ArgumentException("Nao foi possivel identificar a revisao Git do repositorio cadastrado.");
    return await output;
  }
}

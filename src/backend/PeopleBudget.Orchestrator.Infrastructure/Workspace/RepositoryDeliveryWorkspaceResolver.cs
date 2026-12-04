using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.Infrastructure.Workspace;

public sealed class RepositoryDeliveryWorkspaceResolver : IRepositoryDeliveryWorkspaceResolver
{
  public async Task<RepositoryRevisionInfo> ResolveAsync(ExecutionWorkspaceInfo portalWorkspace, string? deliveredPath, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(deliveredPath)) throw new DomainException("Implementador deve informar repository_path, o checkout realmente utilizado, no contrato de saida.");
    var path = Path.GetFullPath(deliveredPath);
    var source = Path.GetFullPath(portalWorkspace.SourceRepositoryPath);
    if (!Directory.Exists(path) || !Directory.Exists(source)) throw new DomainException("Checkout entregue ou repositorio do Portal indisponivel neste host.");
    var expected = await GitAsync(source, ["rev-parse", "--path-format=absolute", "--git-common-dir"], ct);
    var actual = await GitAsync(path, ["rev-parse", "--path-format=absolute", "--git-common-dir"], ct);
    var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    if (!string.Equals(expected.Trim(), actual.Trim(), comparison)) throw new DomainException("Checkout entregue nao pertence ao repositorio cadastrado no Portal.");
    var branch = (await GitAsync(path, ["branch", "--show-current"], ct)).Trim();
    if (!branch.Equals(portalWorkspace.WorkingBranch, StringComparison.Ordinal))
      throw new DomainException($"Checkout entregue esta na branch '{branch}'; esperada '{portalWorkspace.WorkingBranch}'.");
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    void Append(string text) => hash.AppendData(Encoding.UTF8.GetBytes(text));
    Append(await GitAsync(path, ["rev-parse", "HEAD"], ct));
    Append(await GitAsync(path, ["diff", "--binary", "HEAD"], ct));
    var untracked = await GitAsync(path, ["ls-files", "--others", "--exclude-standard", "-z"], ct);
    foreach (var file in untracked.Split('\0', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal))
    {
      var fullPath = Path.GetFullPath(Path.Combine(path, file));
      if (!fullPath.StartsWith(path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, comparison))
        throw new DomainException("Arquivo fora do checkout na verificacao de revisao.");
      var link = new FileInfo(fullPath).ResolveLinkTarget(true);
      if (link is not null && !link.FullName.StartsWith(path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, comparison))
        throw new DomainException("Link fora do checkout na verificacao de revisao.");
      Append(file);
      hash.AppendData(SHA256.HashData(await File.ReadAllBytesAsync(fullPath, ct)));
    }
    return new RepositoryRevisionInfo(portalWorkspace with { RepositoryPath = path }, Convert.ToHexString(hash.GetHashAndReset()));
  }

  private static async Task<string> GitAsync(string directory, string[] args, CancellationToken ct)
  {
    using var process = new Process { StartInfo = new ProcessStartInfo("git") {
      WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true } };
    foreach (var arg in args) process.StartInfo.ArgumentList.Add(arg);
    process.Start();
    var output = process.StandardOutput.ReadToEndAsync(ct);
    var error = process.StandardError.ReadToEndAsync(ct);
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(30));
    try { await process.WaitForExitAsync(timeout.Token); }
    catch (OperationCanceledException)
    {
      if (!process.HasExited) process.Kill(true);
      if (!ct.IsCancellationRequested) throw new DomainException("Verificacao de Git excedeu 30 segundos.");
      throw;
    }
    if (process.ExitCode != 0) throw new DomainException("Nao foi possivel conferir Git no checkout entregue: " + await error);
    return await output;
  }
}

using System.Diagnostics;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

public class RepositoryEvidenceTests : IDisposable
{
  private readonly string _root = Path.Combine(Path.GetTempPath(), "workflow-evidence-" + Guid.NewGuid().ToString("N"));
  private ExecutionWorkspaceInfo Workspace(string repo) => new(_root, repo, repo, "DRH-1", Path.Combine(_root, "artifacts"), Path.Combine(_root, "logs"));

  private static async Task Git(string repo, params string[] args)
  {
    using var process = new Process { StartInfo = new ProcessStartInfo("git") { WorkingDirectory = repo, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true } };
    foreach (var arg in args) process.StartInfo.ArgumentList.Add(arg);
    process.Start();
    var output = process.StandardOutput.ReadToEndAsync();
    var error = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    Assert.True(process.ExitCode == 0, await output + await error);
  }

  [Fact]
  public async Task CheckoutMustBelongToPortalRepositoryAndIssueBranchAndFingerprintTracksChanges()
  {
    var repo = Path.Combine(_root, "repo"); Directory.CreateDirectory(repo);
    await Git(repo, "init", "--initial-branch=master");
    await Git(repo, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--allow-empty", "-m", "baseline");
    var worktree = Path.Combine(_root, "worktree");
    await Git(repo, "worktree", "add", "-b", "DRH-1", worktree);
    var resolver = new RepositoryDeliveryWorkspaceResolver();
    var first = await resolver.ResolveAsync(Workspace(repo), worktree, default);
    await File.WriteAllTextAsync(Path.Combine(worktree, "implementation.txt"), "current revision");
    var second = await resolver.ResolveAsync(Workspace(repo), worktree, default);
    Assert.NotEqual(first.Fingerprint, second.Fingerprint);
    Assert.Equal(worktree, second.Workspace.RepositoryPath);
    await Assert.ThrowsAsync<DomainException>(() => resolver.ResolveAsync(Workspace(repo), repo, default));
    var unrelated = Path.Combine(_root, "unrelated"); Directory.CreateDirectory(unrelated);
    await Git(unrelated, "init", "--initial-branch=DRH-1");
    await Assert.ThrowsAsync<DomainException>(() => resolver.ResolveAsync(Workspace(repo), unrelated, default));
  }

  [Fact]
  public async Task NpmGatesExecuteCurrentScriptsAndPersistCommandAndResult()
  {
    var repo = Path.Combine(_root, "node"); Directory.CreateDirectory(repo);
    await File.WriteAllTextAsync(Path.Combine(repo, "package.json"), """{"scripts":{"build":"node -e \"process.stdout.write('current build')\"","test":"node --test"}}""");
    await File.WriteAllTextAsync(Path.Combine(repo, "current.test.cjs"), "require('node:test')('current revision',()=>require('node:assert/strict').equal(process.env.CI,'true'));");
    var options = Options.Create(new ExecutionAutomationSettings());
    var build = await new DotnetBuildRunner(options).RunAsync(Workspace(repo));
    var tests = await new DotnetTestRunner(options).RunAsync(Workspace(repo));
    Assert.Equal("Success", build.Status);
    Assert.Equal("Success", tests.Status);
    Assert.Contains("npm run build", build.Output);
    Assert.Contains("current revision", tests.Output);
    Assert.True(File.Exists(Path.Combine(_root, "logs", "test.log")));
  }

  [Fact]
  public async Task DotnetGatesRequireAFreshTrxWithAnExecutedTest()
  {
    var repo = Path.Combine(_root, "actual-dotnet"); Directory.CreateDirectory(repo);
    await File.WriteAllTextAsync(Path.Combine(repo, "ActualTests.csproj"), """
      <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework><IsTestProject>true</IsTestProject><RestoreIgnoreFailedSources>true</RestoreIgnoreFailedSources><NuGetAudit>false</NuGetAudit></PropertyGroup><ItemGroup>
      <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.12.0" />
      <PackageReference Include="xunit" Version="2.9.2" />
      <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
      </ItemGroup></Project>
      """);
    await File.WriteAllTextAsync(Path.Combine(repo, "CurrentTest.cs"), "public class CurrentTest { [Xunit.Fact] public void CurrentRevision() => Xunit.Assert.Equal(2, 1+1); }");
    var options = Options.Create(new ExecutionAutomationSettings());
    var build = await new DotnetBuildRunner(options).RunAsync(Workspace(repo));
    Assert.True(build.Status == "Success", build.Error + build.Output);
    var tests = await new DotnetTestRunner(options).RunAsync(Workspace(repo));
    Assert.True(tests.Status == "Success", tests.Error + tests.Output);
    Assert.Single(Directory.GetFiles(Path.Combine(_root, "logs"), "*.trx", SearchOption.AllDirectories));
  }

  [Fact]
  public async Task ZeroTestsCannotBeReportedAsPassedEvenIfDotnetReturnsSuccess()
  {
    var repo = Path.Combine(_root, "dotnet"); Directory.CreateDirectory(repo);
    await File.WriteAllTextAsync(Path.Combine(repo, "EmptyTests.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net9.0</TargetFramework><RestoreIgnoreFailedSources>true</RestoreIgnoreFailedSources></PropertyGroup></Project>");
    await File.WriteAllTextAsync(Path.Combine(repo, "Empty.sln"), """
      Microsoft Visual Studio Solution File, Format Version 12.00
      Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "EmptyTests", "EmptyTests.csproj", "{11111111-1111-1111-1111-111111111111}"
      EndProject
      Global
        GlobalSection(SolutionConfigurationPlatforms) = preSolution
          Debug|Any CPU = Debug|Any CPU
        EndGlobalSection
        GlobalSection(ProjectConfigurationPlatforms) = postSolution
          {11111111-1111-1111-1111-111111111111}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
          {11111111-1111-1111-1111-111111111111}.Debug|Any CPU.Build.0 = Debug|Any CPU
        EndGlobalSection
      EndGlobal
      """);
    var options = Options.Create(new ExecutionAutomationSettings());
    var build = await new DotnetBuildRunner(options).RunAsync(Workspace(repo));
    Assert.Equal("Success", build.Status);
    var tests = await new DotnetTestRunner(options).RunAsync(Workspace(repo));
    Assert.Equal("Failed", tests.Status);
    Assert.Contains("TRX atual", tests.Error);
  }

  public void Dispose()
  {
    var target = Path.GetFullPath(_root);
    Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), target, StringComparison.OrdinalIgnoreCase);
    Assert.StartsWith("workflow-evidence-", Path.GetFileName(target));
    if (Directory.Exists(target))
    {
      foreach (var file in Directory.EnumerateFiles(target, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        File.SetAttributes(file, FileAttributes.Normal);
      Directory.Delete(target, true);
    }
  }
}

using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

// TryResolveNodeShim traduz um shim npm (.cmd) para (node.exe, loader.js) para
// permitir spawn direto via PTY. Logica pura sobre um .cmd/.js em disco.
public class CliSessionManagerNodeShimTests : IDisposable
{
  private readonly string _dir;

  public CliSessionManagerNodeShimTests()
  {
    _dir = Path.Combine(Path.GetTempPath(), "pb-shim-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_dir);
  }

  public void Dispose()
  {
    try { Directory.Delete(_dir, recursive: true); } catch { /* ignore */ }
  }

  private string WriteFile(string name, string content)
  {
    var path = Path.Combine(_dir, name);
    File.WriteAllText(path, content);
    return path;
  }

  [Fact]
  public void ResolvesNodeAndLoader_FromNpmCmdShim()
  {
    var loaderRel = Path.Combine("node_modules", "@github", "copilot", "npm-loader.js");
    var loaderAbs = Path.Combine(_dir, loaderRel);
    Directory.CreateDirectory(Path.GetDirectoryName(loaderAbs)!);
    File.WriteAllText(loaderAbs, "// loader");
    var nodeExe = WriteFile("node.exe", "stub");
    var cmd = WriteFile("copilot.cmd",
      "@ECHO off\r\nSET dp0=%~dp0\r\n\"%_prog%\" \"%dp0%\\node_modules\\@github\\copilot\\npm-loader.js\" %*\r\n");

    var ok = CliSessionManager.TryResolveNodeShim(cmd, out var resolvedNode, out var resolvedLoader);

    Assert.True(ok);
    Assert.Equal(nodeExe, resolvedNode);
    Assert.Equal(loaderAbs, resolvedLoader);
  }

  [Fact]
  public void FallsBackToPathNode_WhenSiblingNodeMissing()
  {
    var loaderAbs = Path.Combine(_dir, "npm-loader.js");
    File.WriteAllText(loaderAbs, "// loader");
    var cmd = WriteFile("copilot.cmd", "\"%_prog%\" \"%dp0%\\npm-loader.js\" %*\r\n");

    var ok = CliSessionManager.TryResolveNodeShim(cmd, out var resolvedNode, out var resolvedLoader);

    Assert.True(ok);
    Assert.Equal("node", resolvedNode);
    Assert.Equal(loaderAbs, resolvedLoader);
  }

  [Fact]
  public void ResolvesNodeFromSearchPath_WhenSiblingMissing()
  {
    var loaderAbs = Path.Combine(_dir, "npm-loader.js");
    File.WriteAllText(loaderAbs, "// loader");
    var cmd = WriteFile("copilot.cmd", "\"%_prog%\" \"%dp0%\\npm-loader.js\" %*\r\n");

    var nodeHome = Path.Combine(_dir, "nodehome");
    Directory.CreateDirectory(nodeHome);
    var nodeExe = Path.Combine(nodeHome, "node.exe");
    File.WriteAllText(nodeExe, "stub");
    var searchPath = Path.Combine(_dir, "ausente") + Path.PathSeparator + nodeHome;

    var ok = CliSessionManager.TryResolveNodeShim(cmd, out var resolvedNode, out var resolvedLoader, searchPath);

    Assert.True(ok);
    Assert.Equal(nodeExe, resolvedNode);
    Assert.Equal(loaderAbs, resolvedLoader);
  }

  [Fact]
  public void PrefersSiblingNode_OverSearchPath()
  {
    var loaderAbs = Path.Combine(_dir, "npm-loader.js");
    File.WriteAllText(loaderAbs, "// loader");
    var siblingNode = WriteFile("node.exe", "stub");
    var cmd = WriteFile("copilot.cmd", "\"%_prog%\" \"%dp0%\\npm-loader.js\" %*\r\n");

    var nodeHome = Path.Combine(_dir, "nodehome");
    Directory.CreateDirectory(nodeHome);
    File.WriteAllText(Path.Combine(nodeHome, "node.exe"), "stub");

    var ok = CliSessionManager.TryResolveNodeShim(cmd, out var resolvedNode, out _, nodeHome);

    Assert.True(ok);
    Assert.Equal(siblingNode, resolvedNode);
  }

  [Fact]
  public void FallsBackToBareNode_WhenSearchPathHasNoNode()
  {
    var loaderAbs = Path.Combine(_dir, "npm-loader.js");
    File.WriteAllText(loaderAbs, "// loader");
    var cmd = WriteFile("copilot.cmd", "\"%_prog%\" \"%dp0%\\npm-loader.js\" %*\r\n");

    var ok = CliSessionManager.TryResolveNodeShim(
      cmd, out var resolvedNode, out _, Path.Combine(_dir, "ausente"));

    Assert.True(ok);
    Assert.Equal("node", resolvedNode);
  }

  [Fact]
  public void ReturnsFalse_ForNativeExe()
  {
    var exe = WriteFile("claude.exe", "stub");

    var ok = CliSessionManager.TryResolveNodeShim(exe, out _, out _);

    Assert.False(ok);
  }

  [Fact]
  public void ReturnsFalse_WhenLoaderFileMissing()
  {
    // Shim aponta para um .js que nao existe em disco.
    var cmd = WriteFile("copilot.cmd", "\"%_prog%\" \"%dp0%\\node_modules\\x\\ghost.js\" %*\r\n");

    var ok = CliSessionManager.TryResolveNodeShim(cmd, out _, out _);

    Assert.False(ok);
  }

  [Fact]
  public void ReturnsFalse_WhenCmdHasNoLoaderReference()
  {
    var cmd = WriteFile("weird.cmd", "@ECHO off\r\necho hello\r\n");

    var ok = CliSessionManager.TryResolveNodeShim(cmd, out _, out _);

    Assert.False(ok);
  }
}

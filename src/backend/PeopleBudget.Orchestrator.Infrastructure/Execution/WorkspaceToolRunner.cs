using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Shared.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Execution;

/// <summary>Ferramentas locais da rota API. Alteracoes passam pelos hooks do harness.</summary>
public sealed class WorkspaceToolRunner(IWorkspaceToolGuard guard, IUserToolPaths toolPaths) : IWorkspaceToolRunner
{
  private const int MaxText = 64_000;
  private static readonly HashSet<string> Implementers = new(StringComparer.OrdinalIgnoreCase)
    { "ExpertDeveloper", "FrontendSpecialist", "TestAutomation" };

  public async Task<MCPToolResult> InvokeAsync(WorkspaceToolContext context, WorkspaceToolCall call, CancellationToken ct)
  {
    var started = DateTime.UtcNow;
    var write = call.Operation is "write" or "delete" or "run";
    try
    {
      var root = call.Root switch
      {
        "repository" => context.Workspace.RepositoryPath,
        "deliverables" => context.Workspace.DeliverablesPath,
        "knowledge" when !write => context.Workspace.KnowledgeBasePath,
        _ => throw new InvalidOperationException("Raiz invalida ou somente leitura. Use repository, deliverables ou knowledge.")
      };
      if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        throw new InvalidOperationException("O caminho solicitado nao esta disponivel no workspace desta atividade.");
      var path = ResolvePath(root, call.Path);
      if (call.Root == "repository" && (call.Operation is "write" or "delete") && !Implementers.Contains(context.AgentName))
        throw new InvalidOperationException("Este agente nao tem papel de implementacao para alterar o repositorio.");
      string? preflightNotice = null;
      if (write)
        preflightNotice = await guard.EnsureAllowedAsync(context, call, path, "PreToolUse", ct);

      string output;
      switch (call.Operation)
      {
        case "list":
          output = JsonSerializer.Serialize(Directory.EnumerateFileSystemEntries(path)
            .Where(p => !new FileInfo(p).Attributes.HasFlag(FileAttributes.ReparsePoint))
            .Take(500).Select(p => Path.GetRelativePath(root, p).Replace('\\', '/')));
          break;
        case "read":
          if (new FileInfo(path).Length > MaxText * 4)
            throw new InvalidOperationException("Arquivo muito grande. Use um comando de busca ou leitura parcial.");
          var bytes = await File.ReadAllBytesAsync(path, ct);
          output = JsonSerializer.Serialize(new { hash = Convert.ToHexString(SHA256.HashData(bytes)), content = Encoding.UTF8.GetString(bytes) });
          break;
        case "write":
          if (call.Content is null || call.Content.Length > 1_000_000)
            throw new InvalidOperationException("Informe conteudo de ate 1 MB.");
          await EnsureHashAsync(path, call.ExpectedHash, ct);
          Directory.CreateDirectory(Path.GetDirectoryName(path)!);
          await File.WriteAllTextAsync(path, call.Content, new UTF8Encoding(false), ct);
          output = "Arquivo gravado.";
          break;
        case "delete":
          await EnsureHashAsync(path, call.ExpectedHash, ct);
          File.Delete(path);
          output = "Arquivo removido.";
          break;
        case "run":
          if (call.Root != "repository")
            throw new InvalidOperationException("Comandos executam somente no repositorio da atividade.");
          if (string.IsNullOrWhiteSpace(call.Command))
            throw new InvalidOperationException("Informe o comando.");
          var info = new ProcessStartInfo(OperatingSystem.IsWindows() ? "powershell.exe" : "/bin/sh")
          {
            WorkingDirectory = path, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true
          };
          foreach (var argument in OperatingSystem.IsWindows()
            ? new[] { "-NoProfile", "-NonInteractive", "-Command", call.Command }
            : new[] { "-c", call.Command }) info.ArgumentList.Add(argument);
          foreach (var name in IntegrationEnvironment.CredentialVariables) info.Environment.Remove(name);
          info.Environment.Remove("OPENAI_API_KEY");
          info.Environment.Remove("CODEX_API_KEY");
          info.Environment["PATH"] = toolPaths.ComposePath(Environment.GetEnvironmentVariable("PATH"));
          output = await RunAsync(info, TimeSpan.FromSeconds(Math.Clamp(call.TimeoutSeconds, 1, 600)), ct);
          break;
        default:
          throw new InvalidOperationException("Operacao desconhecida.");
      }

      if (write)
      {
        var postNotice = await guard.EnsureAllowedAsync(context, call, path, "PostToolUse", ct);
        output = string.Join("\n", new[] { output, preflightNotice, postNotice }.Where(text => !string.IsNullOrWhiteSpace(text)));
      }
      return new MCPToolResult(true, Limit(output), ServerName: "workspace", ToolName: "workspace_" + call.Operation,
        AccessMode: write ? "write" : "read", StartedAt: started, CompletedAt: DateTime.UtcNow, InvocationSource: "api-workspace");
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return new MCPToolResult(false, "", ex.Message, "workspace", "workspace_" + call.Operation,
        write ? "write" : "read", started, DateTime.UtcNow, InvocationSource: "api-workspace");
    }
  }

  private static async Task EnsureHashAsync(string path, string? expectedHash, CancellationToken ct)
  {
    if (!File.Exists(path))
    {
      if (!string.IsNullOrEmpty(expectedHash)) throw new InvalidOperationException("O arquivo foi removido desde a leitura. Confira o estado atual.");
      return;
    }
    var hash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path, ct)));
    if (!string.Equals(hash, expectedHash, StringComparison.OrdinalIgnoreCase))
      throw new InvalidOperationException("Leia o arquivo e informe seu hash atual antes de sobrescrever ou remover.");
  }

  internal static string ResolvePath(string root, string relative)
  {
    if (Path.IsPathRooted(relative) || relative.Contains(':'))
      throw new InvalidOperationException("Informe um caminho relativo a raiz selecionada.");
    var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    var path = Path.GetFullPath(Path.Combine(fullRoot, relative));
    var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    if (path != fullRoot && !path.StartsWith(fullRoot + Path.DirectorySeparatorChar, comparison))
      throw new InvalidOperationException("O caminho sai da raiz autorizada.");
    for (var current = path; current is not null; current = Path.GetDirectoryName(current))
    {
      if ((File.Exists(current) || Directory.Exists(current)) && File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
        throw new InvalidOperationException("Links simbolicos e juncoes nao sao permitidos nesta ferramenta.");
      if (string.Equals(current, fullRoot, comparison)) break;
    }
    if (Path.GetRelativePath(fullRoot, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        .Any(part => part.Equals(".git", StringComparison.OrdinalIgnoreCase) || part.Equals(".env", StringComparison.OrdinalIgnoreCase)
          || part.Equals(".npmrc", StringComparison.OrdinalIgnoreCase) || part.Equals("auth.json", StringComparison.OrdinalIgnoreCase)))
      throw new InvalidOperationException("Arquivo de controle ou credencial protegido.");
    return path;
  }

  internal static async Task<string> RunAsync(ProcessStartInfo info, TimeSpan timeout, CancellationToken ct, string? stdin = null)
  {
    info.RedirectStandardInput = stdin is not null;
    using var process = new Process { StartInfo = info };
    process.Start();
    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
    deadline.CancelAfter(timeout);
    var stdout = ReadLimitedAsync(process.StandardOutput, deadline.Token);
    var stderr = ReadLimitedAsync(process.StandardError, deadline.Token);
    try
    {
      if (stdin is not null)
      {
        await process.StandardInput.WriteAsync(stdin.AsMemory(), deadline.Token);
        process.StandardInput.Close();
      }
      await process.WaitForExitAsync(deadline.Token);
      var output = await stdout;
      var error = await stderr;
      if (process.ExitCode != 0)
        throw new InvalidOperationException($"Processo terminou com codigo {process.ExitCode}: {Limit(output + "\n" + error)}");
      return Limit(output + (string.IsNullOrWhiteSpace(error) ? "" : "\n" + error));
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      throw new InvalidOperationException($"Comando excedeu o limite de {timeout.TotalSeconds:0} segundos.");
    }
    finally
    {
      if (!process.HasExited) process.Kill(entireProcessTree: true);
      try { await Task.WhenAll(stdout, stderr); } catch (OperationCanceledException) { }
    }
  }

  private static async Task<string> ReadLimitedAsync(StreamReader reader, CancellationToken ct)
  {
    var text = new StringBuilder();
    var buffer = new char[4096];
    int count;
    while ((count = await reader.ReadAsync(buffer, ct)) > 0)
      if (text.Length < MaxText) text.Append(buffer, 0, Math.Min(count, MaxText - text.Length));
    return text.ToString();
  }

  private static string Limit(string text) => text.Length > MaxText ? text[..MaxText] + "\n[saida truncada]" : text;
}

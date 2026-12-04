using System.Text;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Automation;

public class ApplyPatchImplementationRunner : IRepositoryImplementationRunner
{
  private readonly ExecutionAutomationSettings _settings;

  public ApplyPatchImplementationRunner(IOptions<ExecutionAutomationSettings> settings)
  {
    _settings = settings.Value;
  }

  public async Task<RepositoryCommandResult> RunAsync(
    ExecutionWorkspaceInfo workspace,
    string implementationOutput,
    CancellationToken ct = default)
  {
    var startedAt = DateTime.UtcNow;

    if (!_settings.EnableImplementation)
      return Skip(workspace, "Repository implementation disabled by configuration.", startedAt);

    if (string.IsNullOrWhiteSpace(workspace.RepositoryPath) || !Directory.Exists(workspace.RepositoryPath))
      return Skip(workspace, "Working repository is not available for implementation.", startedAt);

    if (string.IsNullOrWhiteSpace(implementationOutput))
      return Skip(workspace, "LLM output is empty; no repository changes to apply.", startedAt);

    if (implementationOutput.Contains("NO_REPOSITORY_CHANGES", StringComparison.OrdinalIgnoreCase))
      return Skip(workspace, "LLM reported that no repository changes are required.", startedAt);

    var patchContent = ExtractPatchContent(implementationOutput);
    if (string.IsNullOrWhiteSpace(patchContent))
      return Skip(workspace, "No apply_patch block found in the LLM output.", startedAt);

    Directory.CreateDirectory(workspace.ArtifactsPath);
    var artifactPath = Path.Combine(workspace.ArtifactsPath, "implementation.patch");
    await File.WriteAllTextAsync(artifactPath, patchContent, ct);

    try
    {
      var operations = PatchDocumentParser.Parse(patchContent);
      foreach (var operation in operations)
        await ApplyOperationAsync(workspace.RepositoryPath, operation, ct);

      var completedAt = DateTime.UtcNow;
      return new RepositoryCommandResult(
        "repository.implement",
        workspace.RepositoryPath,
        "Success",
        $"Applied {operations.Count} patch operation(s) to {workspace.RepositoryPath}. Artifact: {artifactPath}",
        null,
        startedAt,
        completedAt);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return new RepositoryCommandResult(
        "repository.implement",
        workspace.RepositoryPath,
        "Failed",
        $"Patch artifact: {artifactPath}",
        ex.Message,
        startedAt,
        DateTime.UtcNow);
    }
  }

  private static RepositoryCommandResult Skip(ExecutionWorkspaceInfo workspace, string reason, DateTime startedAt)
  {
    var now = DateTime.UtcNow;
    return new RepositoryCommandResult(
      "repository.implement",
      string.IsNullOrWhiteSpace(workspace.RepositoryPath) ? workspace.RootPath : workspace.RepositoryPath,
      "Skipped",
      reason,
      null,
      startedAt,
      now);
  }

  private static string? ExtractPatchContent(string output)
  {
    var beginIndex = output.IndexOf("*** Begin Patch", StringComparison.Ordinal);
    if (beginIndex < 0)
      return null;

    var endIndex = output.IndexOf("*** End Patch", beginIndex, StringComparison.Ordinal);
    if (endIndex < 0)
      return null;

    var endMarkerLength = "*** End Patch".Length;
    return output.Substring(beginIndex, endIndex + endMarkerLength - beginIndex).Trim();
  }

  private static async Task ApplyOperationAsync(
    string repositoryPath,
    PatchOperation operation,
    CancellationToken ct)
  {
    switch (operation)
    {
      case AddFileOperation addFile:
        {
          var fullPath = ResolvePath(repositoryPath, addFile.Path);
          Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
          await File.WriteAllTextAsync(fullPath, string.Join('\n', addFile.Lines), ct);
          break;
        }
      case DeleteFileOperation deleteFile:
        {
          var fullPath = ResolvePath(repositoryPath, deleteFile.Path);
          if (File.Exists(fullPath))
            File.Delete(fullPath);
          break;
        }
      case UpdateFileOperation updateFile:
        await ApplyUpdateAsync(repositoryPath, updateFile, ct);
        break;
      default:
        throw new InvalidOperationException($"Unsupported patch operation '{operation.GetType().Name}'.");
    }
  }

  private static async Task ApplyUpdateAsync(
    string repositoryPath,
    UpdateFileOperation operation,
    CancellationToken ct)
  {
    var sourcePath = ResolvePath(repositoryPath, operation.Path);
    if (!File.Exists(sourcePath))
      throw new FileNotFoundException($"Cannot update missing file '{operation.Path}'.", sourcePath);

    var originalText = await File.ReadAllTextAsync(sourcePath, ct);
    var lineEnding = originalText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var lines = SplitLines(originalText);
    var searchStart = 0;

    foreach (var hunk in operation.Hunks)
    {
      var oldBlock = hunk.Lines
        .Where(line => line.Kind != '+')
        .Select(line => line.Content)
        .ToList();

      var newBlock = hunk.Lines
        .Where(line => line.Kind != '-')
        .Select(line => line.Content)
        .ToList();

      if (oldBlock.Count == 0)
        throw new InvalidOperationException($"Patch for '{operation.Path}' contains an insertion hunk without anchor context.");

      var matchIndex = FindBlock(lines, oldBlock, searchStart);
      if (matchIndex < 0)
        throw new InvalidOperationException($"Patch hunk could not be applied to '{operation.Path}'.");

      lines.RemoveRange(matchIndex, oldBlock.Count);
      lines.InsertRange(matchIndex, newBlock);
      searchStart = matchIndex + newBlock.Count;
    }

    var finalPath = string.IsNullOrWhiteSpace(operation.MoveTo)
      ? sourcePath
      : ResolvePath(repositoryPath, operation.MoveTo);

    Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);
    var updatedText = string.Join(lineEnding, lines);
    await File.WriteAllTextAsync(finalPath, updatedText, ct);

    if (!string.IsNullOrWhiteSpace(operation.MoveTo) &&
        !string.Equals(sourcePath, finalPath, StringComparison.OrdinalIgnoreCase) &&
        File.Exists(sourcePath))
      File.Delete(sourcePath);
  }

  private static List<string> SplitLines(string content)
    => content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();

  private static int FindBlock(List<string> content, List<string> block, int startIndex)
  {
    for (var i = startIndex; i <= content.Count - block.Count; i++)
    {
      var matches = true;
      for (var j = 0; j < block.Count; j++)
      {
        if (!string.Equals(content[i + j], block[j], StringComparison.Ordinal))
        {
          matches = false;
          break;
        }
      }

      if (matches)
        return i;
    }

    return -1;
  }

  private static string ResolvePath(string repositoryPath, string relativePath)
  {
    var normalized = relativePath.Replace('/', Path.DirectorySeparatorChar);
    return Path.GetFullPath(Path.Combine(repositoryPath, normalized));
  }

  private abstract record PatchOperation(string Path);

  private sealed record AddFileOperation(string Path, List<string> Lines) : PatchOperation(Path);

  private sealed record DeleteFileOperation(string Path) : PatchOperation(Path);

  private sealed record UpdateFileOperation(
    string Path,
    string? MoveTo,
    List<PatchHunk> Hunks) : PatchOperation(Path);

  private sealed record PatchHunk(List<PatchLine> Lines);

  private sealed record PatchLine(char Kind, string Content);

  private static class PatchDocumentParser
  {
    public static List<PatchOperation> Parse(string patchContent)
    {
      var lines = patchContent.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
      var operations = new List<PatchOperation>();

      for (var i = 0; i < lines.Length; i++)
      {
        var line = lines[i];

        if (line.StartsWith("*** Add File: ", StringComparison.Ordinal))
        {
          var path = line["*** Add File: ".Length..].Trim();
          var content = new List<string>();

          for (i++; i < lines.Length && !lines[i].StartsWith("*** ", StringComparison.Ordinal); i++)
          {
            if (lines[i].StartsWith('+'))
              content.Add(lines[i][1..]);
          }

          i--;
          operations.Add(new AddFileOperation(path, content));
          continue;
        }

        if (line.StartsWith("*** Delete File: ", StringComparison.Ordinal))
        {
          operations.Add(new DeleteFileOperation(line["*** Delete File: ".Length..].Trim()));
          continue;
        }

        if (line.StartsWith("*** Update File: ", StringComparison.Ordinal))
        {
          var path = line["*** Update File: ".Length..].Trim();
          string? moveTo = null;
          var hunks = new List<PatchHunk>();
          var currentLines = new List<PatchLine>();

          for (i++; i < lines.Length && !lines[i].StartsWith("*** ", StringComparison.Ordinal); i++)
          {
            var current = lines[i];

            if (current.StartsWith("*** Move to: ", StringComparison.Ordinal))
            {
              moveTo = current["*** Move to: ".Length..].Trim();
              continue;
            }

            if (current.StartsWith("@@", StringComparison.Ordinal))
            {
              if (currentLines.Count > 0)
              {
                hunks.Add(new PatchHunk(currentLines));
                currentLines = new List<PatchLine>();
              }

              continue;
            }

            if (current.Length == 0)
              continue;

            var kind = current[0];
            if (kind is '+' or '-' or ' ')
              currentLines.Add(new PatchLine(kind, current[1..]));
          }

          if (currentLines.Count > 0)
            hunks.Add(new PatchHunk(currentLines));

          i--;
          operations.Add(new UpdateFileOperation(path, moveTo, hunks));
        }
      }

      return operations;
    }
  }
}

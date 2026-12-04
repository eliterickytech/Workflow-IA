using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Shared.Auth;

public sealed record InstalledHarnessProfile(string Repository, string ProjectSlug, string GatewayUrl)
{
  public static string DirectoryFor(string home) => Path.Combine(home, ".peoplebudget", "harness");
  public static string FileFor(string home) => Path.Combine(DirectoryFor(home), "profile.json");

  public static InstalledHarnessProfile? Read(string home) => ReadFile(FileFor(home));

  public static InstalledHarnessProfile? ReadFile(string path)
  {
    try
    {
      var json = JsonNode.Parse(File.ReadAllText(path));
      var root = json?["repository"]?.GetValue<string>();
      var slug = json?["projectSlug"]?.GetValue<string>();
      var gateway = json?["gatewayUrl"]?.GetValue<string>();
      if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root)
          || string.IsNullOrWhiteSpace(slug) || !Uri.TryCreate(gateway, UriKind.Absolute, out var url)
          || url.Scheme is not ("http" or "https") || url.UserInfo.Length > 0 || url.Query.Length > 0 || url.Fragment.Length > 0
          || !url.AbsolutePath.TrimEnd('/').EndsWith("/mcp", StringComparison.Ordinal))
        return null;

      return new(root, slug, url.AbsoluteUri);
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException)
    {
      return null;
    }
  }
}

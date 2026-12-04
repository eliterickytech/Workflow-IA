using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Shared.Git;

/// <summary>Fronteira compartilhada de acesso a dados; independe do nome do agente ou do repositorio Git.</summary>
public static partial class MongoChangeScope
{
  [GeneratedRegex(@"\bIMongoCollection\b|\bIMongoDatabase\b|\bBuilders\s*<|\bFilterDefinition\b|\bUpdateDefinition\b|\bSortDefinition\b|\bProjectionDefinition\b|\bPipelineDefinition\b|\bIAggregateFluent\b|\bIFindFluent\b|\.AsQueryable\s*\(")]
  private static partial Regex DriverRegex();

  [GeneratedRegex(@"(?:^|/)[^/]*(?:Repository|Repositories|Dao)[^/]*(?:/|$)", RegexOptions.IgnoreCase)]
  private static partial Regex RepositoryPathRegex();

  [GeneratedRegex(@"(?:^|/)[^/]*(?:Query|Queries)[^/]*(?:/|$)", RegexOptions.IgnoreCase)]
  private static partial Regex QueryPathRegex();

  [GeneratedRegex(@"\.Find(?:Async)?\s*\(|\.Aggregate(?:Async)?\s*\(|\.CountDocuments(?:Async)?\s*\(|\.Distinct(?:Async)?\s*\(|\bFilter\.")]
  private static partial Regex QueryCallRegex();

  [GeneratedRegex(@"(?:^|[._-])(?:unit|integration|functional)?tests?(?:[._-]|$)", RegexOptions.IgnoreCase)]
  private static partial Regex TestSegmentRegex();

  [GeneratedRegex(@"Tests?\.cs$", RegexOptions.IgnoreCase)]
  private static partial Regex TestFileRegex();

  [GeneratedRegex(@"(?:^|[._-])Migrations?(?:[._-]|$)", RegexOptions.IgnoreCase)]
  private static partial Regex MigrationSegmentRegex();

  public static bool IsCandidate(string path)
  {
    var normalized = path.Replace('\\', '/');
    if (!normalized.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return false;
    var segments = normalized.Split('/');
    return !segments.Any(s => TestSegmentRegex().IsMatch(s) || MigrationSegmentRegex().IsMatch(s))
      && !TestFileRegex().IsMatch(segments[^1]);
  }

  public static bool RequiresReview(string path, string? before, string? after)
    => IsCandidate(path) && (RepositoryPathRegex().IsMatch(path.Replace('\\', '/'))
      || DriverRegex().IsMatch(before ?? "") || DriverRegex().IsMatch(after ?? "")
      || QueryPathRegex().IsMatch(path.Replace('\\', '/')) && (QueryCallRegex().IsMatch(before ?? "") || QueryCallRegex().IsMatch(after ?? "")));
}

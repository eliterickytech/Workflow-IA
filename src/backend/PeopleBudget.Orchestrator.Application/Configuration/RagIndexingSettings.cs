using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Configuration;

/// <summary>
/// Settings for the RAG freshness automation (RIC-45): background polling of the
/// knowledge repositories.
/// </summary>
public class RagIndexingSettings
{
  public const string SectionName = "KnowledgeIndexing";

  /// <summary>Enables the background freshness poller. Disabled by default.</summary>
  public bool Enabled { get; set; }

  /// <summary>Interval, in minutes, between freshness poll cycles.</summary>
  public int PollIntervalMinutes { get; set; } = 15;

  /// <summary>Maximum number of repositories reindexed in parallel per cycle.</summary>
  public int MaxParallelRepos { get; set; } = 2;
}

using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

public sealed record SpecPublishOutcome(
  bool Ok,
  string? Message,
  string? Version,
  string? TrackerUrl,
  int PendingCount);

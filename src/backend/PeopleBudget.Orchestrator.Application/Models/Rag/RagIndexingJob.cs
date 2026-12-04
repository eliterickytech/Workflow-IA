using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>Job de indexacao RAG dos artefatos de uma atividade materializada (RIC-148).</summary>
public sealed record RagIndexingJob(Guid SubProjectId, string Issue, string MaterializedPath, Guid Actor);

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>Identidade da conexao de embeddings usada na operacao atual.</summary>
public interface IRagUserContext
{
  string? UserIdOrEmail { get; set; }
  Guid? ProjectId { get; set; }
}

namespace PeopleBudget.Orchestrator.RAG.Embeddings;

public interface IOpenAIConnectionContextAccessor : Application.Interfaces.Rag.IRagUserContext { }

public class OpenAIConnectionContextAccessor : IOpenAIConnectionContextAccessor
{
  public string? UserIdOrEmail { get; set; }
  public Guid? ProjectId { get; set; }
}

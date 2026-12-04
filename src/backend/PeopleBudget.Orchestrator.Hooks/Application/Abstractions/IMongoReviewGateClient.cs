namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

public sealed record MongoReviewGateResult(bool Allowed, string Reason);
public interface IMongoReviewGateClient
{
  MongoReviewGateResult Check(string executionId, string repository, string revision);
}

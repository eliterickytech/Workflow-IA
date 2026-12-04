using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Gerenciador singleton abre um escopo de banco por operacao; nao captura IMongoDatabase scoped.</summary>
public sealed class ScopedCliDurableSessionStore(IServiceScopeFactory scopes) : ICliDurableSessionStore
{
  public async Task<CliDurableSession?> GetAsync(Guid id, CancellationToken ct)
  {
    using var scope = scopes.CreateScope();
    return await new MongoCliDurableSessionStore(scope.ServiceProvider.GetRequiredService<IMongoDatabase>()).GetAsync(id, ct);
  }

  public async Task<bool> SaveAsync(CliDurableSession session, long expectedRevision, CancellationToken ct)
  {
    using var scope = scopes.CreateScope();
    return await new MongoCliDurableSessionStore(scope.ServiceProvider.GetRequiredService<IMongoDatabase>()).SaveAsync(session, expectedRevision, ct);
  }
}

using Mongo2Go;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

// Fixture compartilhada: sobe UM mongod real (Mongo2Go) para TODOS os testes de
// repositorio Mongo, e registra os class maps/serializers do app
// (MongoClassMapRegistration e idempotente). Subir o mongod custa ~alguns
// segundos, por isso e ICollectionFixture (uma instancia para a colecao inteira).
public sealed class MongoFixture : IDisposable
{
  private readonly MongoDbRunner _runner;
  public IMongoDatabase Database { get; }

  public MongoFixture()
  {
    // Serializers de Guid/VO + class maps dos aggregates. Idempotente.
    MongoClassMapRegistration.Register();

    _runner = MongoDbRunner.Start();
    var client = new MongoClient(_runner.ConnectionString);
    Database = client.GetDatabase("orchestrator_tests");
  }

  // Limpa uma colecao antes de um teste para isolamento (os repos usam nomes
  // fixos de colecao; a colecao "mongo" do xUnit serializa as classes de teste).
  public IMongoCollection<T> Reset<T>(string name)
  {
    Database.DropCollection(name);
    return Database.GetCollection<T>(name);
  }

  public void Dispose() => _runner.Dispose();
}

// Todas as classes de teste de repositorio usam [Collection("mongo")] para
// compartilhar o mesmo mongod e rodar de forma serializada (sem interferencia
// entre colecoes de nome fixo).
[CollectionDefinition("mongo")]
public sealed class MongoCollectionDefinition : ICollectionFixture<MongoFixture>;

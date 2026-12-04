
namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// Cobre a fabrica de OpenAIClient: sem conexao devolve null; com conexao valida
// instancia o cliente. A conexao real com a API nao e exercitada.
public class OpenAIClientFactoryTests
{
  private readonly IOpenAIConnectionResolver _resolver = Substitute.For<IOpenAIConnectionResolver>();

  private OpenAIClientFactory NewFactory() => new(_resolver);

  [Fact]
  public async Task CreateAsync_WhenNoConnection_ReturnsNull()
  {
    _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns((ResolvedOpenAIConnection?)null);

    var client = await NewFactory().CreateAsync();

    Assert.Null(client);
  }

  [Fact]
  public async Task CreateAsync_WhenConnectionResolved_ReturnsClient()
  {
    var connection = new ResolvedOpenAIConnection(
      "sk-abcdefghijklmnopqrstuvwxyz", "gpt-4o-mini", "text-embedding-3-large", "test");
    _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(connection);

    var client = await NewFactory().CreateAsync();

    Assert.NotNull(client);
  }
}

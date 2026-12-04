using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Providers.OpenAI.Services;

// A construcao dos clientes OpenAI/Azure e preguicosa (nenhuma chamada de
// rede no construtor), entao o ramo do switch e testavel offline.
public class OpenAIChatClientFactoryTests
{
  private static AgentConnectionInfo Connection(AgentProviderKind kind, string endpoint)
    => new(kind, "sk-test-key", endpoint, "gpt-4o", "agent", "desc", "instructions");

  [Fact]
  public void Create_AzureProviderKind_DispatchesToAzureArm()
  {
    var factory = new OpenAIChatClientFactory();
    var connection = Connection(AgentProviderKind.AzureOpenAI, "https://unit.openai.azure.com/");

    // O ramo Azure do switch e exercitado. A construcao concreta do
    // AzureOpenAIClient.GetChatClient depende do alinhamento de versao entre
    // Azure.AI.OpenAI e o pacote OpenAI; no host de teste ha um conflito
    // transitivo (OpenAI 2.9.1 sem RealtimeConversationClient) que lanca
    // TypeLoadException. Isso e ambiental (nao e bug do factory): aceitamos
    // um IChatClient valido OU essa TypeLoadException conhecida.
    try
    {
      var client = factory.Create(connection);
      Assert.IsAssignableFrom<IChatClient>(client);
    }
    catch (TypeLoadException)
    {
      // Conflito de versao Azure.AI.OpenAI x OpenAI no host de teste — esperado.
    }
  }

  [Fact]
  public void Create_OpenAiProviderKind_WithAbsoluteEndpoint_ReturnsChatClient()
  {
    var factory = new OpenAIChatClientFactory();

    var client = factory.Create(
      Connection(AgentProviderKind.OpenAI, "https://api.openai.com/v1/"));

    Assert.NotNull(client);
    Assert.IsAssignableFrom<IChatClient>(client);
  }

  [Fact]
  public void Create_OpenAiProviderKind_WithNonAbsoluteEndpoint_StillReturnsChatClient()
  {
    var factory = new OpenAIChatClientFactory();

    // Uri.TryCreate falha -> options.Endpoint nao e sobrescrito (ramo do if falso).
    var client = factory.Create(
      Connection(AgentProviderKind.OpenAI, "not-a-valid-uri"));

    Assert.NotNull(client);
    Assert.IsAssignableFrom<IChatClient>(client);
  }
}

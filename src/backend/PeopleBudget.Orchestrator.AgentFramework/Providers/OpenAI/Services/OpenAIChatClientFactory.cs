using System.ClientModel;
using System.ClientModel.Primitives;
using Azure.AI.OpenAI;
using Microsoft.Extensions.AI;
using OpenAI;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;

namespace PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;

public class OpenAIChatClientFactory : IOpenAIChatClientFactory
{
  private readonly HttpClient? _httpClient;

  public OpenAIChatClientFactory(HttpClient? httpClient = null) => _httpClient = httpClient;

  public IChatClient Create(AgentConnectionInfo connection)
  {
    if (string.IsNullOrWhiteSpace(connection.ApiKey))
      throw new InvalidOperationException("Execucao por API exige uma API key valida no perfil do usuario. Configure o token ou selecione a sessao CLI.");

    if (connection.ProviderKind == AgentProviderKind.OpenAI && OpenAIModelCapabilities.RequiresResponses(connection.Model))
    {
#pragma warning disable OPENAI001 // Responses API e necessaria para modelos Codex.
      return CreateOpenAIClient(connection).GetResponsesClient().AsIChatClient(connection.Model);
#pragma warning restore OPENAI001
    }

    return connection.ProviderKind switch
    {
      AgentProviderKind.AzureOpenAI => new AzureOpenAIClient(
          new Uri(connection.Endpoint),
          new ApiKeyCredential(connection.ApiKey))
        .GetChatClient(connection.Model)
        .AsIChatClient(),
      _ => CreateOpenAIClient(connection).GetChatClient(connection.Model).AsIChatClient()
    };
  }

  private OpenAIClient CreateOpenAIClient(AgentConnectionInfo connection)
  {
    var options = new OpenAIClientOptions();
    if (_httpClient is not null)
      options.Transport = new HttpClientPipelineTransport(_httpClient);

    if (Uri.TryCreate(connection.Endpoint, UriKind.Absolute, out var endpoint))
      options.Endpoint = endpoint;

    return new OpenAIClient(new ApiKeyCredential(connection.ApiKey), options);
  }
}

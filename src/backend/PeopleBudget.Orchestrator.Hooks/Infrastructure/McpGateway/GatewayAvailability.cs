using System.Net;
using System.Net.Sockets;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

/// <summary>
/// Gateway fora do ar NAO e erro da ponte. Sessao em que a pessoa respondeu "Nao" ao harness nunca
/// sobe a API; a ponte, que a CLI abre junto com a sessao, ficava em erro ("recusou a conexao") e a
/// CLI mostrava o servidor MCP quebrado. Agora a ponte segue no ar sem tools, tenta de tempos em
/// tempos e, quando a API sobe (o "Sim" roda o <c>start-workflow-ai</c>), avisa a CLI que a lista de
/// tools mudou.
/// </summary>
public static class GatewayAvailability
{
  /// <summary>Intervalo entre tentativas enquanto a API nao responde (dobra a cada falha seguida; veja
  /// <see cref="GatewayCatalogMonitor.NextDelay"/>).</summary>
  public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

  /// <summary>Limita cada conexao/sondagem para nao bloquear a descoberta de tools da CLI.</summary>
  public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

  /// <summary>Mensagem da chamada de tool com a API fora.</summary>
  public const string UnavailableMessage =
    "A API do orquestrador esta indisponivel. Aguarde a subida do ambiente iniciada pelo harness; "
    + "a ponte tenta recuperar a conexao automaticamente.";

  public static bool IsRecoverable(Exception exception)
    => IsUnavailable(exception) || StatusCode(exception) is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
      || StatusCode(exception) is { } status && (int)status >= 500;

  /// <summary>Diagnostico sem mensagem bruta de excecao, que pode conter dados de autenticacao.</summary>
  public static string Describe(Exception exception) => StatusCode(exception) switch
  {
    HttpStatusCode.Unauthorized => "Autenticacao recusada (HTTP 401). Gere ou renove o token do harness "
      + "em Configuracao pessoal > Token do harness e execute a Sincronizacao do Ambiente no Portal.",
    HttpStatusCode.Forbidden => "Acesso negado (HTTP 403). Confira o usuario, o projeto ativo e as permissoes no Portal.",
    HttpStatusCode.TooManyRequests => "O gateway limitou as chamadas (HTTP 429). A ponte espera mais entre as tentativas; "
      + "se persistir, feche sessoes antigas do Claude/Copilot abertas nesta maquina.",
    { } status when (int)status >= 500 => $"O gateway retornou HTTP {(int)status}. Confira os registros da API.",
    _ when IsUnavailable(exception) => UnavailableMessage,
    _ => $"Falha ao consultar ou atualizar o catalogo MCP ({exception.GetType().Name}). "
      + "Confira a saida do servidor peoplebudget e os registros da API.",
  };

  private static HttpStatusCode? StatusCode(Exception exception)
  {
    for (var current = exception; current is not null; current = current.InnerException)
      if (current is HttpRequestException { StatusCode: { } status })
        return status;
    return null;
  }

  /// <summary>Falha de conexao (API fora do ar), e nao erro de uma tool que chegou a executar.</summary>
  public static bool IsUnavailable(Exception exception)
  {
    for (var current = exception; current is not null; current = current.InnerException)
    {
      if (current is SocketException)
        return true;
      if (current is HttpRequestException { StatusCode: null })
        return true;
      if (current is TaskCanceledException or TimeoutException)
        return true;
    }

    return false;
  }
}

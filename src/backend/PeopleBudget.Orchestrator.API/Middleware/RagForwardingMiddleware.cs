using System.Net.Http.Headers;

namespace PeopleBudget.Orchestrator.API.Middleware;

/// <summary>
/// Encaminha <c>/api/rag/**</c> para o host do RAG (PeopleBudget.Orchestrator.RAG.Api).
///
/// <para>O RAG virou um host separado para poder trocar de estrategia de recuperacao sem tocar
/// no orquestrador. Isso criou um problema de ENDERECO: em desenvolvimento o proxy do vite podia
/// mandar <c>/api/rag</c> para a outra porta, mas com o Portal embutido
/// (<c>PEOPLEBUDGET_BUNDLED</c>) quem serve o frontend e esta API, nao ha proxy nenhum, e as
/// chamadas batiam aqui e voltavam 404 - as telas de conhecimento ficavam vazias sem dizer por
/// que.</para>
///
/// <para>Encaminhar daqui resolve os dois modos com UM caminho so: o frontend sempre chama
/// <c>/api/rag</c> na mesma origem de que foi servido. Sem CORS, sem URL de RAG no cliente, e -
/// o que mais importa - o caminho exercitado em desenvolvimento e o mesmo que roda embutido.
/// Configurar dois caminhos diferentes foi o que deixou o defeito passar.</para>
///
/// <para>Repassa metodo, corpo, query e cabecalhos, incluindo <c>Authorization</c>: a RAG.Api
/// valida o mesmo token. Cabecalhos de conexao (<c>Transfer-Encoding</c>, <c>Connection</c>)
/// ficam de fora porque pertencem ao salto de rede, nao a mensagem.</para>
///
/// <para>RAG fora do ar devolve <c>503</c> dizendo qual host nao respondeu, em vez de um 404 que
/// se confunde com rota inexistente.</para>
/// </summary>
public sealed class RagForwardingMiddleware
{
  /// <summary>Prefixo encaminhado. Tudo abaixo dele pertence ao host de RAG.</summary>
  public const string Prefix = "/api/rag";

  /// <summary>Nome do <see cref="HttpClient"/> nomeado usado no encaminhamento.</summary>
  public const string HttpClientName = "rag-forwarding";

  private static readonly string[] HopByHopHeaders =
  [
    "Connection", "Keep-Alive", "Proxy-Authenticate", "Proxy-Authorization",
    "TE", "Trailer", "Transfer-Encoding", "Upgrade", "Host"
  ];

  private readonly RequestDelegate _next;
  private readonly IHttpClientFactory _httpClientFactory;
  private readonly ILogger<RagForwardingMiddleware> _logger;

  public RagForwardingMiddleware(
    RequestDelegate next,
    IHttpClientFactory httpClientFactory,
    ILogger<RagForwardingMiddleware> logger)
  {
    _next = next;
    _httpClientFactory = httpClientFactory;
    _logger = logger;
  }

  public async Task InvokeAsync(HttpContext context)
  {
    if (!context.Request.Path.StartsWithSegments(Prefix, StringComparison.OrdinalIgnoreCase))
    {
      await _next(context);
      return;
    }

    var client = _httpClientFactory.CreateClient(HttpClientName);
    var target = new Uri(
      client.BaseAddress!,
      context.Request.Path + context.Request.QueryString);

    using var forwarded = new HttpRequestMessage(
      new HttpMethod(context.Request.Method), target);

    if (CarriesBody(context.Request.Method))
    {
      forwarded.Content = new StreamContent(context.Request.Body);
      if (!string.IsNullOrWhiteSpace(context.Request.ContentType))
        forwarded.Content.Headers.ContentType =
          MediaTypeHeaderValue.Parse(context.Request.ContentType);
    }

    foreach (var header in context.Request.Headers)
    {
      if (HopByHopHeaders.Contains(header.Key, StringComparer.OrdinalIgnoreCase))
        continue;

      if (!forwarded.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
        forwarded.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
    }

    HttpResponseMessage response;
    try
    {
      response = await client.SendAsync(
        forwarded, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                               && !context.RequestAborted.IsCancellationRequested)
    {
      _logger.LogWarning(
        ex, "RAG em {Target} nao respondeu ao encaminhar {Path}.", client.BaseAddress, context.Request.Path);

      context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
      await context.Response.WriteAsJsonAsync(new
      {
        message = $"O servico de RAG ({client.BaseAddress}) nao respondeu. "
                  + "Suba PeopleBudget.Orchestrator.RAG.Api ou ajuste 'Rag:BaseUrl'."
      }, context.RequestAborted);
      return;
    }

    using (response)
    {
      context.Response.StatusCode = (int)response.StatusCode;

      foreach (var header in response.Headers.Concat(response.Content.Headers))
      {
        if (HopByHopHeaders.Contains(header.Key, StringComparer.OrdinalIgnoreCase))
          continue;
        context.Response.Headers[header.Key] = header.Value.ToArray();
      }

      context.Response.Headers.Remove("transfer-encoding");
      await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
    }
  }

  /// <summary>Metodos sem corpo nao devem levar <c>Content</c>: alguns servidores recusam.</summary>
  private static bool CarriesBody(string method)
    => !HttpMethods.IsGet(method)
       && !HttpMethods.IsHead(method)
       && !HttpMethods.IsDelete(method)
       && !HttpMethods.IsTrace(method);
}

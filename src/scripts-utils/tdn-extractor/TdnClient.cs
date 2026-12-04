using System.Net;
using System.Text.Json.Nodes;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>
/// Acesso HTTP ao TDN: REST do Confluence e download de anexos, com o cookie de sessao do
/// navegador e os cabecalhos que a Cloudflare espera.
///
/// <para>O <c>cf_clearance</c> da Cloudflare fica preso ao User-Agent do navegador que o
/// gerou; com outro User-Agent a resposta vira o desafio "Just a moment...". Por isso o
/// User-Agent e configuravel e o padrao imita um Chrome de Windows.</para>
/// </summary>
internal sealed class TdnClient
{
    public const string DefaultBaseUrl = "https://tdn.totvs.com";

    public const string DefaultUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 "
        + "(KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private const int JsonMaxAttempts = 5;
    private const int BinaryMaxAttempts = 3;
    private static readonly TimeSpan RetryBackoff = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RateLimitBackoff = TimeSpan.FromSeconds(60);

    private readonly HttpClient _http;
    private readonly string _cookie;
    private readonly string _userAgent;
    private readonly TimeSpan _throttle;
    private readonly Func<TimeSpan, Task> _delay;
    private readonly TextWriter _log;

    /// <param name="http">Cliente HTTP; os testes injetam um handler falso.</param>
    /// <param name="cookie">Cookie de sessao do Confluence.</param>
    /// <param name="userAgent">User-Agent enviado em toda requisicao.</param>
    /// <param name="throttle">Pausa antes de cada requisicao JSON, contra o rate limit.</param>
    /// <param name="delay">Espera entre tentativas; os testes a trocam por uma que nao espera.</param>
    /// <param name="log">Destino das mensagens de nova tentativa.</param>
    public TdnClient(
        HttpClient http,
        string cookie,
        string? userAgent = null,
        TimeSpan? throttle = null,
        Func<TimeSpan, Task>? delay = null,
        TextWriter? log = null)
    {
        _http = http;
        _cookie = cookie;
        _userAgent = string.IsNullOrWhiteSpace(userAgent) ? DefaultUserAgent : userAgent;
        _throttle = throttle ?? TimeSpan.Zero;
        _delay = delay ?? (wait => Task.Delay(wait));
        _log = log ?? Console.Error;
    }

    /// <summary>Endereco base das requisicoes relativas.</summary>
    public string BaseUrl { get; init; } = DefaultBaseUrl;

    /// <summary>
    /// GET de um recurso JSON. Refaz em erro 5xx, 429 e falha de rede; 429 espera ao menos um
    /// minuto por tentativa, que e o tempo que a Cloudflare costuma segurar o bloqueio.
    /// </summary>
    /// <param name="path">Caminho relativo, com a query ja montada.</param>
    /// <param name="cancellationToken">Cancelamento.</param>
    public async Task<JsonNode> GetJsonAsync(string path, CancellationToken cancellationToken = default)
    {
        string url = BaseUrl + path;
        if (_throttle > TimeSpan.Zero)
        {
            await _delay(_throttle);
        }

        for (int attempt = 1; ; attempt++)
        {
            using HttpRequestMessage request = BuildRequest(url, "application/json, text/javascript, */*; q=0.01", "empty", "cors");
            request.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cancellationToken);
            }
            catch (HttpRequestException exception) when (attempt < JsonMaxAttempts)
            {
                _log.WriteLine($"  [rede] {url}: {exception.Message} (tentativa {attempt}/{JsonMaxAttempts})");
                await _delay(RetryBackoff * attempt);
                continue;
            }

            using (response)
            {
                if (response.IsSuccessStatusCode)
                {
                    string body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return JsonNode.Parse(body) ?? throw new InvalidDataException($"resposta vazia em {url}");
                }

                int status = (int)response.StatusCode;
                bool retryable = status >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests;
                if (retryable && attempt < JsonMaxAttempts)
                {
                    TimeSpan wait = RetryBackoff * attempt;
                    if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    {
                        wait = RateLimitBackoff * attempt;
                        _log.WriteLine($"  [rate limit] {url} - aguardando {wait.TotalSeconds:0}s (tentativa {attempt}/{JsonMaxAttempts})");
                    }

                    await _delay(wait);
                    continue;
                }

                string excerpt = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException(
                    $"HTTP {status} em {url}: {response.ReasonPhrase}. Body: {Truncate(excerpt, 200)}",
                    null,
                    response.StatusCode);
            }
        }
    }

    /// <summary>GET binario de um anexo. Refaz em erro 5xx e falha de rede.</summary>
    /// <param name="urlOrPath">URL absoluta ou caminho relativo ao TDN.</param>
    /// <param name="cancellationToken">Cancelamento.</param>
    public async Task<byte[]> GetBytesAsync(string urlOrPath, CancellationToken cancellationToken = default)
    {
        string url = urlOrPath.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? urlOrPath : BaseUrl + urlOrPath;

        for (int attempt = 1; ; attempt++)
        {
            using HttpRequestMessage request = BuildRequest(url, "image/avif,image/webp,image/apng,image/svg+xml,image/*,*/*;q=0.8", "image", "no-cors");

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cancellationToken);
            }
            catch (HttpRequestException) when (attempt < BinaryMaxAttempts)
            {
                await _delay(RetryBackoff * attempt);
                continue;
            }

            using (response)
            {
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsByteArrayAsync(cancellationToken);
                }

                if ((int)response.StatusCode >= 500 && attempt < BinaryMaxAttempts)
                {
                    await _delay(RetryBackoff * attempt);
                    continue;
                }

                throw new HttpRequestException(
                    $"HTTP {(int)response.StatusCode} em {url}: {response.ReasonPhrase}",
                    null,
                    response.StatusCode);
            }
        }
    }

    private HttpRequestMessage BuildRequest(string url, string accept, string fetchDestination, string fetchMode)
    {
        HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("Cookie", _cookie);
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        request.Headers.TryAddWithoutValidation("Accept", accept);
        request.Headers.TryAddWithoutValidation("Accept-Language", "pt-BR,pt;q=0.9,en-US;q=0.8,en;q=0.7");
        request.Headers.TryAddWithoutValidation("Referer", BaseUrl + "/");
        request.Headers.TryAddWithoutValidation("X-Atlassian-Token", "no-check");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Dest", fetchDestination);
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Mode", fetchMode);
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
        return request;
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];
}

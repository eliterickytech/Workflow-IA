using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace PeopleBudget.Orchestrator.Desktop;

/// <summary>Item de base runtime devolvido pela Fase 0 do preflight.</summary>
/// <param name="Key">Chave estavel do catalogo `prerequisites` (ex.: `dotnet-sdk-9`).</param>
/// <param name="Present">Deteccao satisfeita nesta maquina.</param>
/// <param name="Detail">Primeira linha da saida do comando, ou a razao da recusa.</param>
internal sealed record BaseRuntimeItem(
  [property: JsonPropertyName("key")] string Key,
  [property: JsonPropertyName("present")] bool Present,
  [property: JsonPropertyName("detail")] string? Detail);

internal sealed record BaseRuntimeResponse(
  [property: JsonPropertyName("items")] IReadOnlyList<BaseRuntimeItem>? Items);

/// <summary>Veredito do gate de base runtime no splash.</summary>
/// <param name="Missing">Itens exigidos que faltam nesta maquina; vazio quando esta tudo la.</param>
/// <param name="Conclusive">
/// False quando nao foi possivel obter a resposta do preflight (rede, formato, catalogo
/// vazio). O gate NAO barra nesse caso: ausencia de resposta nao e prova de ausencia de
/// pre-requisito, e travar o app por uma consulta que falhou seria pior que segui-lo.
/// </param>
internal sealed record BaseRuntimeVerdict(IReadOnlyList<BaseRuntimeItem> Missing, bool Conclusive);

/// <summary>
/// Gate de pre-requisitos de base runtime (.NET 9 SDK e Node) no splash, antes de
/// inicializar o WebView2 e navegar para o Portal.
///
/// Consome <c>GET /api/preflight</c> — a Fase 0, liberada sem autenticacao justamente
/// porque precede o login no desktop empacotado. A regra de deteccao (comando e versao
/// aceita) vive na collection `prerequisites`, nao aqui: mudar a versao exigida e editar
/// um documento, nao recompilar o launcher.
///
/// O Portal tem o mesmo gate no <c>PreflightBootGate</c>, com botao de instalacao
/// per-user. Este existe porque aquele so roda DEPOIS de subir o WebView2 e carregar o
/// SPA: faltando o basico, o usuario esperava o boot inteiro para so entao ser barrado.
/// </summary>
internal static class BaseRuntimePreflight
{
  /// <summary>Deteccao roda comando de shell por item (8s de timeout cada no backend);
  /// a folga aqui cobre a soma sem deixar o splash pendurado para sempre.</summary>
  private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

  /// <summary>
  /// O WebView2 nao entra no gate: quem manda nele e o <see cref="WebView2Runtime"/>,
  /// logo em seguida, que consulta a API do proprio runtime e ainda oferece instalar. A
  /// deteccao do catalogo le HKLM\WOW6432Node e nao ve instalacao per-user (HKCU) —
  /// barrar por ela reprovaria maquina com o runtime funcionando.
  /// </summary>
  private const string WebView2Key = "webview2";

  /// <summary>Nome de exibicao por chave. Apenas apresentacao — chave desconhecida cai
  /// no proprio texto da chave, sem impedir o gate de funcionar.</summary>
  private static readonly Dictionary<string, string> DisplayNames = new(StringComparer.OrdinalIgnoreCase)
  {
    ["dotnet-sdk-9"] = ".NET 9 SDK",
    ["node-20"] = "Node 20 ou superior",
    ["node-22"] = "Node 22 ou superior",
  };

  public static async Task<BaseRuntimeVerdict> CheckAsync(Action<string> report)
  {
    report("Validando pre-requisitos do ambiente...");

    BaseRuntimeResponse? response;
    try
    {
      using var http = new HttpClient { Timeout = RequestTimeout };
      response = await http.GetFromJsonAsync<BaseRuntimeResponse>(
        $"{ApiLifetime.ApiBaseUrl}/api/preflight");
    }
    catch (Exception exception)
    {
      DesktopLog.Write($"Preflight de base runtime nao pode ser consultado: {exception.Message}");
      return new BaseRuntimeVerdict([], Conclusive: false);
    }

    var items = response?.Items;
    if (items is null || items.Count == 0)
    {
      DesktopLog.Write(
        "Preflight de base runtime devolveu catalogo VAZIO: nada foi verificado. "
        + "Confira o seed da collection 'prerequisites'.");
      return new BaseRuntimeVerdict([], Conclusive: false);
    }

    var missing = items
      .Where(item => !item.Present)
      .Where(item => !string.Equals(item.Key, WebView2Key, StringComparison.OrdinalIgnoreCase))
      .ToList();

    foreach (var item in items)
      DesktopLog.Write($"Preflight '{item.Key}': present={item.Present} detail={item.Detail}");

    return new BaseRuntimeVerdict(missing, Conclusive: true);
  }

  /// <summary>Mensagem do splash quando o gate barra a subida.</summary>
  public static string BlockedMessage(IReadOnlyList<BaseRuntimeItem> missing)
  {
    var names = string.Join(", ", missing.Select(item =>
      DisplayNames.TryGetValue(item.Key, out var label) ? label : item.Key));

    return $"Requisitos minimos ausentes: {names}."
      + Environment.NewLine
      + "Instale-os nesta maquina e abra o Multi Agentes novamente.";
  }
}

/// <summary>Escreve no log da sessao do desktop (o mesmo arquivo do bootstrap).
/// Silencioso de proposito: log e diagnostico, nunca motivo para derrubar a subida.</summary>
internal static class DesktopLog
{
  public static void Write(string message)
  {
    var file = ApiLifetime.LogFile;
    if (string.IsNullOrWhiteSpace(file)) return;

    try
    {
      System.IO.File.AppendAllText(
        file, $"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}");
    }
    catch (Exception)
    {
    }
  }
}

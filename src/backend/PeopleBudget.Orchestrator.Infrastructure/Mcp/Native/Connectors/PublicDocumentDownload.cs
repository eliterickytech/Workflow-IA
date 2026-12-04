using System.Net;
using System.Net.Sockets;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

internal static class PublicDocumentDownload
{
  public static HttpClient CreateClient() => new(new SocketsHttpHandler {
    AllowAutoRedirect = false, UseProxy = false,
    ConnectCallback = async (context, ct) => {
      var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
      if (addresses.Length == 0 || addresses.Any(IsPrivate))
        throw new DomainException("Download de documentos aceita somente destinos publicos.");
      Exception? last = null;
      foreach (var address in addresses)
      {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try { await socket.ConnectAsync(address, context.DnsEndPoint.Port, ct); return new NetworkStream(socket, ownsSocket: true); }
        catch (SocketException error) { socket.Dispose(); last = error; }
        catch { socket.Dispose(); throw; }
      }
      throw new HttpRequestException("Nao foi possivel conectar ao documento.", last);
    }
  }) { Timeout = TimeSpan.FromSeconds(60) };

  public static async Task<byte[]> ReadAsync(HttpContent content, int limit, CancellationToken ct)
  {
    if (content.Headers.ContentLength > limit) throw new DomainException("Documento excede o limite de tamanho.");
    await using var input = await content.ReadAsStreamAsync(ct);
    using var output = new MemoryStream(); var buffer = new byte[16384]; int read;
    while ((read = await input.ReadAsync(buffer, ct)) > 0)
    {
      if (output.Length + read > limit) throw new DomainException("Documento excede o limite de tamanho.");
      output.Write(buffer, 0, read);
    }
    return output.ToArray();
  }

  internal static bool IsPrivate(IPAddress address)
  {
    if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
    if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)) return true;
    var b = address.GetAddressBytes();
    return address.AddressFamily == AddressFamily.InterNetwork
      ? b[0] is 0 or 10 or 127 || b[0] >= 224 || b[0] == 169 && b[1] == 254 || b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 192 && b[1] == 168 || b[0] == 100 && b[1] is >= 64 and <= 127
      : address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || (b[0] & 0xfe) == 0xfc || b.Take(12).All(x => x == 0);
  }
}

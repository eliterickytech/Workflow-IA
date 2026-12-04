using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

/// <summary>CDP implementado em C#; somente o navegador e um processo, sem driver Node/MCP.</summary>
public sealed class NativeBrowserStore(IHttpClientFactory clients) : IDisposable
{
  private readonly ConcurrentDictionary<(Guid, Guid), Lazy<Task<NativeBrowser>>> _sessions = new();
  private Timer? _sweep;
  private readonly object _timerLock = new();
  public async Task<NativeBrowser> GetAsync(Guid userId, Guid projectId, string? configured, CancellationToken ct)
  {
    lock (_timerLock) _sweep ??= new Timer(_ => Sweep(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    if (_sessions.Count >= 32 && !_sessions.ContainsKey((userId, projectId))) throw new DomainException("Limite de navegadores simultaneos atingido.");
    Sweep();
    var key = (userId, projectId);
    var lazy = _sessions.GetOrAdd(key, _ => new Lazy<Task<NativeBrowser>>(() => NativeBrowser.StartAsync(clients, configured, ct)));
    try { var browser = await lazy.Value.WaitAsync(ct); browser.LastUsed = DateTime.UtcNow; return browser; }
    catch { if (lazy.Value.IsFaulted || lazy.Value.IsCanceled) _sessions.TryRemove(new KeyValuePair<(Guid, Guid), Lazy<Task<NativeBrowser>>>(key, lazy)); throw; }
  }
  public void Close(Guid userId, Guid projectId)
  {
    if (_sessions.TryRemove((userId, projectId), out var pending) && pending.IsValueCreated)
      _ = DisposeWhenIdle(pending.Value);
  }
  private static async Task DisposeWhenIdle(Task<NativeBrowser> pending)
  {
    try { var browser = await pending; await browser.Operation.WaitAsync(); try { browser.Dispose(); } finally { browser.Operation.Release(); } }
    catch { }
  }
  public void Dispose()
  {
    _sweep?.Dispose();
    foreach (var key in _sessions.Keys) Close(key.Item1, key.Item2);
  }
  private void Sweep()
  {
    foreach (var pair in _sessions.Where(p => p.Value.IsValueCreated && p.Value.Value.IsCompletedSuccessfully && DateTime.UtcNow - p.Value.Value.Result.LastUsed > TimeSpan.FromMinutes(30)))
    {
      var browser = pair.Value.Value.Result;
      if (!browser.Operation.Wait(0)) continue;
      try { if (_sessions.TryRemove(pair)) browser.Dispose(); }
      finally { browser.Operation.Release(); }
    }
  }
}

public sealed class NativeBrowser : IDisposable
{
  private readonly Process _process;
  private readonly string _profile;
  private readonly HttpClient _http;
  private CdpConnection _connection;
  private int _disposed;
  public SemaphoreSlim Operation { get; } = new(1, 1);
  public DateTime LastUsed { get; set; } = DateTime.UtcNow;
  public Dictionary<string, int> Refs { get; } = new();
  public CdpConnection Connection => _connection;
  public int Port { get; }
  public string TargetId { get; private set; }
  private NativeBrowser(Process process, string profile, HttpClient http, int port, string targetId, CdpConnection connection)
    => (_process, _profile, _http, Port, TargetId, _connection) = (process, profile, http, port, targetId, connection);

  public static async Task<NativeBrowser> StartAsync(IHttpClientFactory clients, string? configured, CancellationToken ct)
  {
    var executable = Executable(configured);
    using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
    var profile = Path.Combine(Path.GetTempPath(), "peoplebudget-native-browser", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(profile);
    var info = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
    if (!Path.GetFileName(executable).StartsWith("headless_shell", StringComparison.OrdinalIgnoreCase)) info.ArgumentList.Add("--headless=new");
    foreach (var arg in new[] { "--no-first-run", "--no-default-browser-check", "--disable-extensions", "--disable-background-networking", "--remote-debugging-address=127.0.0.1", "--remote-debugging-port=" + port, "--user-data-dir=" + profile, "about:blank" }) info.ArgumentList.Add(arg);
    var allowed = new HashSet<string>(["PATH", "SystemRoot", "WINDIR", "COMSPEC", "TEMP", "TMP", "USERPROFILE", "LOCALAPPDATA", "APPDATA", "HOME", "DISPLAY", "XDG_RUNTIME_DIR", "LANG"], StringComparer.OrdinalIgnoreCase);
    foreach (var name in info.Environment.Keys.ToArray()) if (!allowed.Contains(name)) info.Environment.Remove(name);
    var process = Process.Start(info) ?? throw new DomainException("Nao foi possivel iniciar o navegador.");
    var http = clients.CreateClient("native-browser-cdp"); http.Timeout = TimeSpan.FromSeconds(5);
    try
    {
      JsonArray? targets = null;
      for (var attempt = 0; attempt < 50; attempt++)
      {
        ct.ThrowIfCancellationRequested();
        if (process.HasExited) throw new DomainException($"O navegador encerrou durante a inicializacao (exit code {process.ExitCode}). Confira a instalacao e as politicas de execucao do navegador no executor.");
        try { targets = JsonNode.Parse(await http.GetStringAsync($"http://127.0.0.1:{port}/json/list", ct))?.AsArray(); if (targets?.Count > 0) break; }
        catch (HttpRequestException) { }
        await Task.Delay(200, ct);
      }
      var page = targets?.FirstOrDefault(t => t?["type"]?.ToString() == "page") ?? throw new DomainException("O navegador nao disponibilizou CDP em 10 segundos.");
      var connection = await CdpConnection.ConnectAsync(page["webSocketDebuggerUrl"]!.ToString(), ct);
      var browser = new NativeBrowser(process, profile, http, port, page["id"]!.ToString(), connection);
      await browser.EnableAsync(ct); return browser;
    }
    catch { try { if (!process.HasExited) { process.Kill(true); process.WaitForExit(3000); } } catch { } process.Dispose(); http.Dispose(); DeleteProfile(profile); throw; }
  }
  public async Task EnableAsync(CancellationToken ct)
  { foreach (var domain in new[] { "Page", "Runtime", "Network", "DOM", "Accessibility" }) await _connection.CallAsync(domain + ".enable", new { }, ct); }
  public async Task<JsonArray> TabsAsync(CancellationToken ct)
    => JsonNode.Parse(await _http.GetStringAsync($"http://127.0.0.1:{Port}/json/list", ct))!.AsArray();
  public async Task SelectTabAsync(string targetId, CancellationToken ct)
  {
    var page = (await TabsAsync(ct)).FirstOrDefault(p => p?["id"]?.ToString() == targetId && p?["type"]?.ToString() == "page")
      ?? throw new DomainException("Aba nao pertence a este navegador.");
    var next = await CdpConnection.ConnectAsync(page["webSocketDebuggerUrl"]!.ToString(), ct);
    _connection.Dispose(); _connection = next; TargetId = targetId; Refs.Clear(); await EnableAsync(ct);
  }
  public async Task<JsonElement> EvaluateAsync(string expression, CancellationToken ct)
  {
    var response = await _connection.CallAsync("Runtime.evaluate", new { expression, returnByValue = true, awaitPromise = true, userGesture = true }, ct);
    if (response.TryGetProperty("exceptionDetails", out _)) throw new DomainException("Javascript retornou excecao no navegador. Confira a expressao e o estado da pagina.");
    return response.GetProperty("result").TryGetProperty("value", out var value) ? value.Clone() : JsonSerializer.SerializeToElement(new { type = response.GetProperty("result").GetProperty("type").GetString() });
  }
  internal static string Executable(string? configured)
  {
    if (!string.IsNullOrWhiteSpace(configured))
    {
      var path = Path.GetFullPath(configured);
      if (File.Exists(path) && new[] { "chrome.exe", "msedge.exe", "chrome", "chromium", "chromium-browser", "google-chrome", "headless_shell.exe", "headless_shell" }.Contains(Path.GetFileName(path))) return path;
      throw new DomainException("NATIVE_BROWSER_EXECUTABLE deve apontar para Chrome, Chromium ou Edge instalado.");
    }
    var candidates = new[] {
      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe"),
      "/usr/bin/google-chrome", "/usr/bin/chromium", "/usr/bin/chromium-browser", "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" };
    return candidates.FirstOrDefault(File.Exists) ?? throw new DomainException("Navegador nao encontrado. Cadastre NATIVE_BROWSER_EXECUTABLE no conector do Portal. Nenhum pacote Node sera instalado.");
  }
  public void Dispose()
  {
    if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
    _connection.Dispose();
    try { if (!_process.HasExited) { _process.Kill(true); _process.WaitForExit(3000); } } catch { }
    _process.Dispose(); _http.Dispose();
    DeleteProfile(_profile);
  }
  private static void DeleteProfile(string profile)
  {
    try
    {
      var boundary = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "peoplebudget-native-browser"));
      var target = Path.GetFullPath(profile);
      if (NativeFileAccess.IsUnder(target, boundary)) Directory.Delete(target, true);
    }
    catch (IOException) { } catch (UnauthorizedAccessException) { }
  }
}

/// <summary>Multiplexacao CDP: eventos e respostas sao lidos sem bloquear dialogs ou chamadas concorrentes.</summary>
public sealed class CdpConnection : IDisposable
{
  private readonly ClientWebSocket _socket = new();
  private readonly CancellationTokenSource _stop = new();
  private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _pending = new();
  private readonly SemaphoreSlim _send = new(1, 1);
  private readonly ConcurrentQueue<JsonElement> _events = new();
  private int _id;
  public IReadOnlyList<JsonElement> Events => _events.ToArray();
  public static async Task<CdpConnection> ConnectAsync(string address, CancellationToken ct)
  {
    var uri = new Uri(address);
    if (uri.Scheme != "ws" || !IPAddress.TryParse(uri.Host, out var ip) || !IPAddress.IsLoopback(ip)) throw new DomainException("Endpoint CDP deve ser local ao executor.");
    var connection = new CdpConnection();
    await connection._socket.ConnectAsync(uri, ct); _ = connection.ReadAsync(); return connection;
  }
  public async Task<JsonElement> CallAsync(string method, object parameters, CancellationToken ct)
  {
    var id = Interlocked.Increment(ref _id);
    var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    _pending[id] = completion;
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token); timeout.CancelAfter(TimeSpan.FromSeconds(60));
    using var registration = timeout.Token.Register(() => completion.TrySetCanceled(timeout.Token));
    try
    {
      var bytes = JsonSerializer.SerializeToUtf8Bytes(new { id, method, @params = parameters });
      await _send.WaitAsync(timeout.Token);
      try { await _socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, timeout.Token); } finally { _send.Release(); }
      return await completion.Task;
    }
    finally { _pending.TryRemove(id, out _); }
  }
  private async Task ReadAsync()
  {
    var buffer = new byte[16384];
    try
    {
      while (!_stop.IsCancellationRequested)
      {
        using var message = new MemoryStream(); ValueWebSocketReceiveResult received;
        do
        {
          received = await _socket.ReceiveAsync(buffer.AsMemory(), _stop.Token);
          if (received.MessageType == WebSocketMessageType.Close) throw new WebSocketException("Navegador desconectado.");
          if (message.Length + received.Count > 30 * 1024 * 1024) throw new DomainException("Resposta CDP excede 30 MB.");
          message.Write(buffer, 0, received.Count);
        } while (!received.EndOfMessage);
        using var document = JsonDocument.Parse(message.ToArray()); var root = document.RootElement;
        if (root.TryGetProperty("id", out var id) && _pending.TryGetValue(id.GetInt32(), out var request))
        {
          if (root.TryGetProperty("error", out var error)) request.TrySetException(new DomainException("Navegador CDP: " + error.GetProperty("message").GetString()));
          else request.TrySetResult(root.GetProperty("result").Clone());
        }
        else if (root.TryGetProperty("method", out _))
        { _events.Enqueue(root.Clone()); while (_events.Count > 1000) _events.TryDequeue(out _); }
      }
    }
    catch (Exception ex)
    { foreach (var request in _pending.Values) request.TrySetException(ex); }
  }
  public void Dispose() { _stop.Cancel(); _socket.Dispose(); foreach (var request in _pending.Values) request.TrySetCanceled(); _stop.Dispose(); }
}

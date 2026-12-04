using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

/// <summary>Dependencias compartilhadas. Nenhuma credencial e obtida do ambiente da maquina.</summary>
public sealed class NativeConnectorServices(
  IHttpClientFactory clients, ICurrentUserService currentUser, IMcpServerRepository servers,
  IMcpCredentialResolver credentials, IProjectSettingsRepository settings,
  NativeMcpInvocationContext context)
{
  public Guid UserId => context.Server?.CallerUserId ?? currentUser.UserId ?? CliSessionUserScope.CurrentUserId
    ?? throw new DomainException("Usuario autenticado ausente na chamada da ferramenta.");
  public Guid ProjectId => context.Server?.ProjectId ?? currentUser.ActiveProjectId ?? CliSessionUserScope.CurrentProjectId
    ?? throw new DomainException("Projeto ativo ausente na chamada da ferramenta.");
  public IProjectSettingsRepository Settings => settings;

  public async Task<NativeConnectorSession> OpenAsync(string key, CancellationToken ct)
  {
    var owner = UserId;
    var project = ProjectId;
    var server = context.Server is { } called
      ? await servers.GetByNameAsync(called.Name, ct)
      : (await servers.GetAllAsync(ct)).SingleOrDefault(s => s.IsActive
          && NativeMcpConnector.Key(s.Command) == key && (s.ProjectId is null || s.ProjectId == project));
    if (server is null || !server.IsActive || NativeMcpConnector.Key(server.Command) != key
        || (server.ProjectId is { } bound && bound != project))
      throw new DomainException($"Conector '{key}' nao esta disponivel no projeto ativo.");
    var resolved = await credentials.ResolveAsync(owner, server, project, ct);
    if (resolved.IsMissing) throw new DomainException(resolved.Problem!);
    return new NativeConnectorSession(server, resolved.Credential?.Token, owner, project);
  }

  public HttpClient HttpClient() => clients.CreateClient("native-connectors");

  public async Task<string> SendAsync(NativeConnectorSession session, HttpMethod method, string url,
    JsonNode? body, CancellationToken ct, string auth = "Bearer", IReadOnlyDictionary<string, string>? headers = null,
    string contentType = "application/json", byte[]? bytes = null)
  {
    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
      throw new DomainException("O conector exige um endpoint HTTPS valido.");
    using var request = new HttpRequestMessage(method, uri);
    if (!string.IsNullOrWhiteSpace(session.Token))
    {
      if (auth == "Basic") request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
        Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + session.Token)));
      else if (auth == "Bearer") request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
      else if (auth.Length > 0) request.Headers.TryAddWithoutValidation(auth, session.Token);
    }
    if (headers is not null)
      foreach (var (name, value) in headers) request.Headers.TryAddWithoutValidation(name, value);
    request.Headers.Accept.ParseAdd("application/json");
    if (bytes is not null)
    {
      request.Content = new ByteArrayContent(bytes);
      request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
    }
    else if (body is not null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, contentType);
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(60));
    using var response = await HttpClient().SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
    if (!response.IsSuccessStatusCode)
      throw new DomainException($"{session.Server.Name}: o servico respondeu HTTP {(int)response.StatusCode} ({response.ReasonPhrase}). Nenhuma escrita foi repetida automaticamente.");
    if (response.Content.Headers.ContentLength > 25 * 1024 * 1024)
      throw new DomainException("Resposta excede o limite de 25 MB do conector.");
    await using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
    using var output = new MemoryStream();
    var buffer = new byte[16384];
    int read;
    while ((read = await input.ReadAsync(buffer, timeout.Token)) > 0)
    {
      if (output.Length + read > 25 * 1024 * 1024) throw new DomainException("Resposta excede 25 MB.");
      output.Write(buffer, 0, read);
    }
    var media = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
    if (media.Contains("json", StringComparison.OrdinalIgnoreCase))
    {
      var text = Encoding.UTF8.GetString(output.ToArray());
      if (string.IsNullOrWhiteSpace(text)) text = "{}";
      if (response.Headers.TryGetValues("x-ms-continuationtoken", out var tokens) && JsonNode.Parse(text) is JsonObject page)
      { page["continuationToken"] = tokens.FirstOrDefault(); return page.ToJsonString(); }
      return text;
    }
    if (media.StartsWith("text/", StringComparison.OrdinalIgnoreCase) || media.Contains("xml"))
      return JsonSerializer.Serialize(new { content = Encoding.UTF8.GetString(output.ToArray()), contentType = media });
    return JsonSerializer.Serialize(new { contentType = media, encoding = "base64", content = Convert.ToBase64String(output.ToArray()) });
  }
}

public sealed record NativeConnectorSession(McpServer Server, string? Token, Guid UserId, Guid ProjectId);

public abstract class NativeConnectorToolSet(string key) : INativeMcpToolSet
{
  public string Key => key;
  public abstract IReadOnlyList<NativeMcpTool> Tools { get; }
  public bool Handles(string toolName) => Tools.Any(t => t.Name == toolName);
  public abstract Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default);

  protected NativeMcpTool Tool(string name, string description, string schema, IReadOnlyList<string>? requires = null)
    => new(name, description, schema, requires, Key);

  protected static JsonObject Arguments(IReadOnlyDictionary<string, object> arguments)
    => JsonSerializer.SerializeToNode(arguments)?.AsObject() ?? [];
  protected static string? Text(JsonObject args, params string[] names)
  {
    foreach (var name in names)
      if (args[name] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text)) return text;
    return null;
  }
  protected static string Required(JsonObject args, params string[] names)
    => Text(args, names) ?? throw new DomainException($"Informe '{names[0]}'.");
  protected static string Id(JsonObject args, params string[] names)
  {
    foreach (var name in names)
      if (args[name] is JsonValue value && !string.IsNullOrWhiteSpace(value.ToString())) return Uri.EscapeDataString(value.ToString());
    throw new DomainException($"Informe '{names[0]}'.");
  }
  protected static string E(string value) => Uri.EscapeDataString(value);
  protected static JsonNode? Copy(JsonObject args, string name) => args[name]?.DeepClone();
}

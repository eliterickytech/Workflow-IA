using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

/// <summary>Ferramentas C# para as APIs dos fornecedores; nao utiliza servidores MCP remotos.</summary>
public sealed class ServiceApiNativeTools(string key, NativeConnectorServices services) : NativeConnectorToolSet(key)
{
  public static readonly IReadOnlyDictionary<string, string[]> Names = new Dictionary<string, string[]>
  {
    ["linear"] = ["list_issues", "get_issue", "create_issue", "update_issue", "list_comments", "create_comment", "list_projects", "list_teams", "list_users"],
    ["notion"] = ["notion-search", "notion-fetch", "notion-create-pages", "notion-update-page", "notion-create-comment", "notion-get-comments", "notion-get-users", "notion-get-self"],
    ["postman"] = ["getAuthenticatedUser", "getWorkspaces", "getWorkspace", "getCollections", "getCollection", "createCollection", "getEnvironments", "getEnvironment", "searchPostmanElements"],
    ["figma"] = ["get_design_context", "get_screenshot", "get_metadata", "get_variable_defs", "get_code_connect_map"],
    ["microsoft-learn"] = ["microsoft_docs_search", "microsoft_docs_fetch", "microsoft_code_sample_search"],
    ["sonarqube"] = ["sonarqube_search_issues", "sonarqube_project_measures", "sonarqube_quality_gate"],
  };
  private IReadOnlyList<NativeMcpTool>? _tools;
  public override IReadOnlyList<NativeMcpTool> Tools => _tools ??= CreateCatalog(Key);
  public static IReadOnlyList<NativeMcpTool> CreateCatalog(string key) => Names[key].Select(name =>
    new NativeMcpTool(name, Description(name), Schema, ConnectorKey: key)).ToArray();
  private static string Description(string name) => name switch {
    "get_design_context" => "Le a arvore e propriedades reais dos nos Figma pela API REST; devolve dados de design, sem codigo gerado pelo MCP do fornecedor.",
    "get_screenshot" => "Renderiza nos Figma e retorna URLs de imagens geradas pela API do Figma.",
    "get_code_connect_map" => "Lista os vinculos de codigo publicados como dev_resources dos nos Figma. Nao equivale aos snippets privados do Code Connect MCP.",
    "microsoft_code_sample_search" => "Pesquisa exemplos de codigo na documentacao Microsoft Learn; retorna referencias reais para leitura.",
    "searchPostmanElements" => "Pesquisa por nome nas collections, workspaces e environments acessiveis pela API key pessoal. Nao pesquisa a rede publica global do Postman.",
    _ => $"{name}: operacao nativa C# na API do servico, com credencial individual do Portal." };

  private const string Schema = """
    {"type":"object","properties":{"id":{"type":"string"},"issueId":{"type":"string"},"pageId":{"type":"string"},"blockId":{"type":"string"},"fileKey":{"type":"string"},"nodeId":{"type":"string"},"url":{"type":"string"},"query":{"type":"string"},"search":{"type":"string"},"language":{"type":"string"},"workspaceId":{"type":"string"},"collectionId":{"type":"string"},"environmentId":{"type":"string"},"teamId":{"type":"string"},"projectId":{"type":"string"},"title":{"type":"string"},"description":{"type":"string"},"body":{"description":"Objeto JSON da API do servico."},"input":{"description":"Objeto JSON de criacao/atualizacao."},"filter":{"type":"object"},"first":{"type":"integer","minimum":1,"maximum":100},"after":{"type":"string"},"page_size":{"type":"integer","minimum":1,"maximum":100},"start_cursor":{"type":"string"},"content":{"description":"Conteudo ou rich_text da operacao."},"parent":{"type":"object"},"properties":{"type":"object"},"children":{"type":"array"},"ids":{"type":"array","items":{"type":"string"}},"format":{"type":"string","enum":["png","svg","jpg","pdf"]},"scale":{"type":"number"},"depth":{"type":"integer","minimum":1,"maximum":20},"component":{"type":"string"},"metricKeys":{"type":"string"}}}
    """;

  public override async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    if (!Handles(toolName)) throw new DomainException("Ferramenta nao pertence a este conector.");
    var a = Arguments(arguments);
    var session = await services.OpenAsync(Key, ct);
    return Key switch {
      "linear" => await Linear(session, toolName, a, ct),
      "notion" => await Notion(session, toolName, a, ct),
      "postman" => await Postman(session, toolName, a, ct),
      "figma" => await Figma(session, toolName, a, ct),
      "microsoft-learn" => await Learn(session, toolName, a, ct),
      "sonarqube" => await Sonar(session, toolName, a, ct),
      _ => throw new DomainException("Conector nao implementado.") };
  }

  private async Task<string> Linear(NativeConnectorSession session, string tool, JsonObject a, CancellationToken ct)
  {
    const string fields = "id identifier title description url state { id name } assignee { id name } team { id key name }";
    var vars = new JsonObject();
    string query;
    if (tool is "create_issue" or "update_issue")
    {
      var input = Copy(a, "input") ?? Copy(a, "body") ?? new JsonObject { ["teamId"] = Copy(a, "teamId"), ["title"] = Copy(a, "title"), ["description"] = Copy(a, "description") };
      vars["input"] = input;
      if (tool == "create_issue") query = "mutation($input:IssueCreateInput!){issueCreate(input:$input){success issue{" + fields + "}}}";
      else { vars["id"] = Required(a, "issueId", "id"); query = "mutation($id:String!,$input:IssueUpdateInput!){issueUpdate(id:$id,input:$input){success issue{" + fields + "}}}"; }
    }
    else if (tool == "create_comment")
    {
      vars["input"] = Copy(a, "input") ?? new JsonObject { ["issueId"] = Required(a, "issueId"), ["body"] = Required(a, "content", "body") };
      query = "mutation($input:CommentCreateInput!){commentCreate(input:$input){success comment{id body url}}}";
    }
    else if (tool is "get_issue" or "list_comments")
    {
      vars["id"] = Required(a, "issueId", "id");
      if (tool == "get_issue") query = "query($id:String!){issue(id:$id){" + fields + "}}";
      else
      {
        vars["first"] = Copy(a, "first") ?? JsonValue.Create(100); vars["after"] = Copy(a, "after");
        query = "query($id:String!,$first:Int,$after:String){issue(id:$id){comments(first:$first,after:$after){nodes{id body createdAt user{id name}}pageInfo{hasNextPage endCursor}}}}";
      }
    }
    else
    {
      vars["first"] = Copy(a, "first") ?? JsonValue.Create(50); vars["after"] = Copy(a, "after");
      var (connection, selection) = tool switch {
        "list_issues" => ("issues", fields), "list_teams" => ("teams", "id key name"),
        "list_users" => ("users", "id name email active"), "list_projects" => ("projects", "id name description url"),
        _ => throw new DomainException("Operacao Linear invalida.") };
      var filter = tool == "list_issues" && a["filter"] is not null;
      if (filter) vars["filter"] = Copy(a, "filter");
      query = "query($first:Int,$after:String" + (filter ? ",$filter:IssueFilter" : "") + "){" + connection + "(first:$first,after:$after" + (filter ? ",filter:$filter" : "") + "){nodes{" + selection + "}pageInfo{hasNextPage endCursor}}}";
    }
    var auth = session.Token?.StartsWith("lin_api_", StringComparison.Ordinal) == true ? "Authorization" : "Bearer";
    var result = await services.SendAsync(session, HttpMethod.Post, "https://api.linear.app/graphql", new JsonObject { ["query"] = query, ["variables"] = vars }, ct, auth);
    if (JsonNode.Parse(result)?["errors"] is JsonArray { Count: > 0 }) throw new DomainException("Linear retornou erro GraphQL. Confira os IDs, campos e permissoes da operacao.");
    return result;
  }

  private async Task<string> Notion(NativeConnectorSession s, string tool, JsonObject a, CancellationToken ct)
  {
    var headers = new Dictionary<string, string> { ["Notion-Version"] = "2022-06-28" };
    var method = HttpMethod.Get; JsonNode? body = null; string path;
    string NodeId(params string[] names)
    {
      var value = Required(a, names);
      if (Uri.TryCreate(value, UriKind.Absolute, out var uri)) value = uri.AbsolutePath.Split('/').Last();
      var match = Regex.Match(value, @"(?:[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}|[0-9a-fA-F]{32})$");
      if (!match.Success) throw new DomainException("Informe um ID Notion valido.");
      return E(match.Value);
    }
    switch (tool)
    {
      case "notion-search": method = HttpMethod.Post; path = "/search"; body = Copy(a, "body") ?? new JsonObject { ["query"] = Text(a, "query", "search"), ["page_size"] = Copy(a, "page_size") ?? JsonValue.Create(50), ["start_cursor"] = Copy(a, "start_cursor") }; break;
      case "notion-fetch":
        var id = NodeId("blockId", "pageId", "id", "url");
        var page = JsonNode.Parse(await services.SendAsync(s, HttpMethod.Get, "https://api.notion.com/v1/" + (Text(a, "blockId") is null ? "pages/" : "blocks/") + id, null, ct, headers: headers));
        var paging = Text(a, "start_cursor") is { } cursor ? "&start_cursor=" + E(cursor) : "";
        var blocks = JsonNode.Parse(await services.SendAsync(s, HttpMethod.Get, "https://api.notion.com/v1/blocks/" + id + "/children?page_size=100" + paging, null, ct, headers: headers));
        return new JsonObject { ["page"] = page, ["children"] = blocks }.ToJsonString();
      case "notion-create-pages": method = HttpMethod.Post; path = "/pages"; body = Copy(a, "body") ?? new JsonObject { ["parent"] = Copy(a, "parent"), ["properties"] = Copy(a, "properties"), ["children"] = Copy(a, "children") }; break;
      case "notion-update-page": method = HttpMethod.Patch; path = "/pages/" + NodeId("pageId", "id"); body = Copy(a, "body") ?? new JsonObject { ["properties"] = Copy(a, "properties") }; break;
      case "notion-create-comment": method = HttpMethod.Post; path = "/comments"; body = Copy(a, "body") ?? new JsonObject { ["parent"] = new JsonObject { ["page_id"] = Required(a, "pageId") }, ["rich_text"] = new JsonArray(new JsonObject { ["text"] = new JsonObject { ["content"] = Required(a, "content") } }) }; break;
      case "notion-get-comments": path = "/comments?block_id=" + NodeId("blockId", "pageId", "id"); break;
      case "notion-get-users": path = "/users?page_size=100"; break;
      case "notion-get-self": path = "/users/me"; break;
      default: throw new DomainException("Operacao Notion invalida.");
    }
    return await services.SendAsync(s, method, "https://api.notion.com/v1" + path, body, ct, headers: headers);
  }

  private async Task<string> Postman(NativeConnectorSession s, string tool, JsonObject a, CancellationToken ct)
  {
    if (tool == "searchPostmanElements")
    {
      var query = Required(a, "query", "search"); var results = new JsonArray();
      foreach (var kind in new[] { "collections", "workspaces", "environments" })
      {
        var response = JsonNode.Parse(await services.SendAsync(s, HttpMethod.Get, "https://api.getpostman.com/" + kind, null, ct, "X-Api-Key"));
        foreach (var item in response?[kind]?.AsArray() ?? [])
          if (item?["name"]?.ToString().Contains(query, StringComparison.OrdinalIgnoreCase) == true)
            results.Add(new JsonObject { ["type"] = kind, ["element"] = item.DeepClone() });
      }
      return new JsonObject { ["scope"] = "Elementos acessiveis pela API key pessoal; sem busca na rede publica global.", ["results"] = results }.ToJsonString();
    }
    var method = HttpMethod.Get; JsonNode? body = null;
    var path = tool switch {
      "getAuthenticatedUser" => "/me", "getWorkspaces" => "/workspaces", "getWorkspace" => "/workspaces/" + Id(a, "workspaceId", "id"),
      "getCollections" => "/collections", "getCollection" => "/collections/" + Id(a, "collectionId", "id"),
      "getEnvironments" => "/environments", "getEnvironment" => "/environments/" + Id(a, "environmentId", "id"),
      "createCollection" => "/collections",
      _ => throw new DomainException("Operacao Postman invalida.") };
    if (tool == "createCollection")
    {
      method = HttpMethod.Post;
      body = Copy(a, "body") ?? new JsonObject { ["collection"] = Copy(a, "input") ?? throw new DomainException("Informe body.collection ou input da collection.") };
    }
    if (Text(a, "workspaceId") is { } workspace && tool is "getCollections" or "getEnvironments" or "createCollection") path += "?workspace=" + E(workspace);
    return await services.SendAsync(s, method, "https://api.getpostman.com" + path, body, ct, "X-Api-Key");
  }

  private async Task<string> Figma(NativeConnectorSession s, string tool, JsonObject a, CancellationToken ct)
  {
    var file = Text(a, "fileKey"); var node = Text(a, "nodeId");
    if (Text(a, "url") is { } address)
    {
      if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || !(uri.Host == "figma.com" || uri.Host.EndsWith(".figma.com", StringComparison.OrdinalIgnoreCase))) throw new DomainException("URL Figma invalida.");
      var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
      if (parts.Length > 1) file ??= parts[1];
      foreach (var pair in uri.Query.TrimStart('?').Split('&'))
        if (pair.StartsWith("node-id=")) node ??= Uri.UnescapeDataString(pair[8..]).Replace('-', ':');
    }
    if (string.IsNullOrWhiteSpace(file)) throw new DomainException("Informe fileKey ou URL Figma.");
    var path = tool switch {
      "get_screenshot" => "/images/" + E(file) + "?ids=" + E(node ?? throw new DomainException("Informe nodeId.")) + "&format=" + E(Text(a, "format") ?? "png"),
      "get_variable_defs" => "/files/" + E(file) + "/variables/local",
      "get_code_connect_map" => "/files/" + E(file) + "/dev_resources" + (node is null ? "" : "?node_ids=" + E(node)),
      _ => "/files/" + E(file) + (node is null ? "" : "/nodes?ids=" + E(node)) };
    if (a["depth"] is JsonValue depth && tool is "get_metadata" or "get_design_context") path += (path.Contains('?') ? "&" : "?") + "depth=" + E(depth.ToString());
    return await services.SendAsync(s, HttpMethod.Get, "https://api.figma.com/v1" + path, null, ct,
      s.Token?.StartsWith("figd_", StringComparison.Ordinal) == true ? "X-Figma-Token" : "Bearer");
  }

  private async Task<string> Learn(NativeConnectorSession s, string tool, JsonObject a, CancellationToken ct)
  {
    if (tool == "microsoft_docs_fetch")
    {
      var url = Required(a, "url");
      if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !(uri.Host == "learn.microsoft.com" || uri.Host == "docs.microsoft.com"))
        throw new DomainException("A leitura exige URL HTTPS de learn.microsoft.com.");
      using var http = services.HttpClient();
      using var request = new HttpRequestMessage(HttpMethod.Get, uri); request.Headers.Accept.ParseAdd("text/markdown");
      using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
      response.EnsureSuccessStatusCode();
      if (response.RequestMessage?.RequestUri?.Host != uri.Host) throw new DomainException("Redirecionamento para outro dominio recusado.");
      var content = System.Text.Encoding.UTF8.GetString(await PublicDocumentDownload.ReadAsync(response.Content, 2_000_000, ct));
      return JsonSerializer.Serialize(new { url, content, contentType = response.Content.Headers.ContentType?.MediaType });
    }
    var query = Required(a, "query", "search") + (tool == "microsoft_code_sample_search" ? " code example " + (Text(a, "language") ?? "") : "");
    return await services.SendAsync(s, HttpMethod.Get, "https://learn.microsoft.com/api/search?search=" + E(query) + "&locale=pt-br&$top=10", null, ct, "");
  }

  private async Task<string> Sonar(NativeConnectorSession s, string tool, JsonObject a, CancellationToken ct)
  {
    if (!s.Server.Environment.TryGetValue("SONARQUBE_URL", out var configured) || !Uri.TryCreate(configured, UriKind.Absolute, out var uri) || uri.Scheme != "https")
      throw new DomainException("Cadastre SONARQUBE_URL HTTPS no conector SonarQube.");
    var component = E(Required(a, "component", "projectId"));
    var path = tool switch {
      "sonarqube_search_issues" => "/api/issues/search?componentKeys=" + component,
      "sonarqube_project_measures" => "/api/measures/component?component=" + component + "&metricKeys=" + E(Required(a, "metricKeys")),
      _ => "/api/qualitygates/project_status?projectKey=" + component };
    return await services.SendAsync(s, HttpMethod.Get, uri.GetLeftPart(UriPartial.Authority) + uri.AbsolutePath.TrimEnd('/') + path, null, ct);
  }
}

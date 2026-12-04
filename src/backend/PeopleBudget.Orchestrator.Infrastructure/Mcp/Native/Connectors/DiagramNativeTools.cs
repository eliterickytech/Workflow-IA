using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

/// <summary>Documentos de diagrama isolados por usuario/projeto, com limite de memoria.</summary>
public sealed class NativeDiagramStore
{
  private readonly ConcurrentDictionary<(Guid User, Guid Project), string> _documents = new();
  public string Read(Guid user, Guid project) => _documents.TryGetValue((user, project), out var xml)
    ? xml : throw new DomainException("Nenhum diagrama aberto nesta sessao de usuario/projeto.");
  public void Save(Guid user, Guid project, string xml)
  {
    if (Encoding.UTF8.GetByteCount(xml) > 2_000_000) throw new DomainException("Diagrama excede 2 MB.");
    if (_documents.Count >= 200 && !_documents.ContainsKey((user, project))) throw new DomainException("Limite de diagramas em memoria atingido.");
    _documents[(user, project)] = xml;
  }
}

public sealed class DiagramNativeTools(NativeConnectorServices services, NativeDiagramStore documents) : NativeConnectorToolSet("drawio")
{
  public static readonly string[] Names = ["open_drawio_xml", "open_drawio_csv", "open_drawio_mermaid", "list_pages", "get_page", "set_page", "search_shapes", "get_drawio_reference"];
  private IReadOnlyList<NativeMcpTool>? _tools;
  public override IReadOnlyList<NativeMcpTool> Tools => _tools ??= CreateCatalog();
  public static IReadOnlyList<NativeMcpTool> CreateCatalog() => Names.Select(name => new NativeMcpTool(name,
    "Draw.io nativo: " + name + ". Documento XML retornado na resposta HTTP, isolado por usuario/projeto. Mermaid aceita flowchart/graph; outros tipos devem ser enviados como XML Draw.io.",
    """{"type":"object","properties":{"xml":{"type":"string"},"content":{"type":"string"},"csv":{"type":"string"},"mermaid":{"type":"string"},"code":{"type":"string"},"pageId":{"type":"string"},"pageName":{"type":"string"},"name":{"type":"string"},"query":{"type":"string"},"topic":{"type":"string"}}}""", ConnectorKey: "drawio")).ToArray();
  public override async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    if (!Handles(toolName)) throw new DomainException("Ferramenta de diagrama desconhecida.");
    var s = await services.OpenAsync(Key, ct); var a = Arguments(arguments);
    if (toolName == "search_shapes") return JsonSerializer.Serialize(new[] { "rectangle", "rounded", "ellipse", "rhombus", "cylinder", "actor", "cloud", "swimlane" }
      .Where(x => x.Contains(Text(a, "query") ?? "", StringComparison.OrdinalIgnoreCase)).Select(x => new { name = x, style = x == "rectangle" ? "rounded=0;whiteSpace=wrap;html=1;" : "shape=" + x + ";whiteSpace=wrap;html=1;" }));
    if (toolName == "get_drawio_reference") return JsonSerializer.Serialize(new {
      format = "mxfile > diagram > mxGraphModel > root > mxCell", pages = "Use list_pages/get_page/set_page.",
      vertex = "mxCell id=... vertex=1 parent=1; mxGeometry x/y/width/height as=geometry",
      edge = "mxCell edge=1 source=<id> target=<id> parent=1; mxGeometry relative=1 as=geometry",
      mermaid = "Conversao nativa de flowchart/graph com arestas --> e labels em colchetes. Use open_drawio_xml para outros tipos." });
    XDocument document;
    switch (toolName)
    {
      case "open_drawio_xml": document = Parse(Required(a, "xml", "content")); break;
      case "open_drawio_mermaid": document = Mermaid(Required(a, "mermaid", "code", "content")); break;
      case "open_drawio_csv": document = Csv(Required(a, "csv", "content")); break;
      default: document = Parse(documents.Read(s.UserId, s.ProjectId)); break;
    }
    if (document.Root?.Name.LocalName != "mxfile")
    {
      if (document.Root?.Name.LocalName != "mxGraphModel") throw new DomainException("XML deve conter mxfile ou mxGraphModel.");
      document = new XDocument(new XElement("mxfile", new XElement("diagram", new XAttribute("id", "page-1"), new XAttribute("name", "Pagina 1"), document.Root)));
    }
    var pages = document.Root!.Elements("diagram").ToList();
    if (toolName == "list_pages") return JsonSerializer.Serialize(pages.Select(p => new { id = p.Attribute("id")?.Value, name = p.Attribute("name")?.Value }));
    if (toolName == "get_page")
    {
      var page = Page(pages, a);
      return JsonSerializer.Serialize(new { id = page.Attribute("id")?.Value, name = page.Attribute("name")?.Value, xml = page.ToString(SaveOptions.DisableFormatting) });
    }
    if (toolName == "set_page")
    {
      var model = Parse(Required(a, "xml", "content"));
      var graph = model.Root?.Name.LocalName == "mxGraphModel" ? model.Root : model.Descendants("mxGraphModel").SingleOrDefault();
      if (graph is null) throw new DomainException("A pagina exige mxGraphModel XML descompactado.");
      var page = Page(pages, a); page.ReplaceNodes(new XElement(graph));
      if (Text(a, "pageName", "name") is { } name) page.SetAttributeValue("name", name);
    }
    var xml = document.ToString(SaveOptions.DisableFormatting); documents.Save(s.UserId, s.ProjectId, xml);
    return JsonSerializer.Serialize(new { format = "drawio", mimeType = "application/vnd.jgraph.mxfile", fileName = "diagram.drawio", xml,
      pages = document.Root.Elements("diagram").Select(p => new { id = p.Attribute("id")?.Value, name = p.Attribute("name")?.Value }) });
  }
  private static XElement Page(List<XElement> pages, JsonObject a)
    => pages.FirstOrDefault(p => Text(a, "pageId") is { } id && p.Attribute("id")?.Value == id || Text(a, "pageName") is { } name && p.Attribute("name")?.Value == name)
      ?? (pages.Count == 1 && Text(a, "pageId", "pageName") is null ? pages[0] : throw new DomainException("Pagina nao encontrada. Consulte list_pages."));
  private static XDocument Parse(string xml)
  {
    if (xml.Length > 2_000_000) throw new DomainException("Diagrama excede 2 MB.");
    using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2_000_000 });
    return XDocument.Load(reader);
  }
  private static XDocument Graph(IReadOnlyList<(string Id, string Label)> nodes, IReadOnlyList<(string From, string To, string Label)> edges)
  {
    var root = new XElement("root", new XElement("mxCell", new XAttribute("id", "0")), new XElement("mxCell", new XAttribute("id", "1"), new XAttribute("parent", "0")));
    var index = 0;
    foreach (var (id, label) in nodes)
    {
      root.Add(new XElement("mxCell", new XAttribute("id", id), new XAttribute("value", label), new XAttribute("vertex", "1"), new XAttribute("parent", "1"), new XAttribute("style", "rounded=1;whiteSpace=wrap;html=0;"),
        new XElement("mxGeometry", new XAttribute("x", 40 + index % 4 * 200), new XAttribute("y", 40 + index / 4 * 120), new XAttribute("width", 160), new XAttribute("height", 70), new XAttribute("as", "geometry")))); index++;
    }
    foreach (var (from, to, label) in edges)
      root.Add(new XElement("mxCell", new XAttribute("id", "edge-" + Guid.NewGuid().ToString("N")), new XAttribute("edge", "1"), new XAttribute("parent", "1"), new XAttribute("source", from), new XAttribute("target", to), new XAttribute("value", label),
        new XElement("mxGeometry", new XAttribute("relative", "1"), new XAttribute("as", "geometry"))));
    return new XDocument(new XElement("mxGraphModel", root));
  }
  internal static XDocument Mermaid(string input)
  {
    var lines = input.Replace("\r", "").Split(['\n', ';'], StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => !x.StartsWith("%%")).ToList();
    if (lines.Count == 0 || !Regex.IsMatch(lines[0], @"^(flowchart|graph)\s+(TD|TB|BT|LR|RL)\s*$")) throw new DomainException("Conversao Mermaid nativa aceita flowchart/graph. Envie outros tipos como XML Draw.io.");
    var nodes = new Dictionary<string, string>(); var edges = new List<(string, string, string)>();
    const string node = "([A-Za-z_][A-Za-z0-9_]*)(?:\\[([^\\]]+)\\])?";
    foreach (var line in lines.Skip(1))
    {
      var match = Regex.Match(line, "^" + node + @"\s*-->\s*(?:\|([^|]+)\|\s*)?" + node + "$", RegexOptions.CultureInvariant);
      if (match.Success)
      {
        nodes[match.Groups[1].Value] = match.Groups[2].Success ? match.Groups[2].Value : nodes.GetValueOrDefault(match.Groups[1].Value) ?? match.Groups[1].Value;
        nodes[match.Groups[4].Value] = match.Groups[5].Success ? match.Groups[5].Value : nodes.GetValueOrDefault(match.Groups[4].Value) ?? match.Groups[4].Value;
        edges.Add((match.Groups[1].Value, match.Groups[4].Value, match.Groups[3].Value)); continue;
      }
      match = Regex.Match(line, "^" + node + "$");
      if (!match.Success) throw new DomainException("Sintaxe Mermaid nao suportada: envie XML Draw.io para preservar o diagrama.");
      nodes[match.Groups[1].Value] = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[1].Value;
    }
    return Graph(nodes.Select(p => (p.Key, p.Value)).ToArray(), edges);
  }
  internal static XDocument Csv(string input)
  {
    var rows = new List<string[]>();
    using var parser = new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(input));
    parser.SetDelimiters(","); parser.HasFieldsEnclosedInQuotes = true; parser.CommentTokens = ["#"];
    while (!parser.EndOfData) { var fields = parser.ReadFields(); if (fields is not null) rows.Add(fields); }
    if (rows.Count < 2) throw new DomainException("CSV exige cabecalho e ao menos um registro.");
    var columns = rows[0]; var label = Array.FindIndex(columns, x => x.Equals("label", StringComparison.OrdinalIgnoreCase)); if (label < 0) label = 0;
    var identity = Array.FindIndex(columns, x => x.Equals("id", StringComparison.OrdinalIgnoreCase));
    var parent = Array.FindIndex(columns, x => x.Equals("parent", StringComparison.OrdinalIgnoreCase));
    if (rows.Skip(1).Any(row => row.Length != columns.Length)) throw new DomainException("Todas as linhas do CSV devem ter as mesmas colunas do cabecalho.");
    var nodes = rows.Skip(1).Select((row, i) => (Id: identity >= 0 ? row[identity] : "node-" + i, Label: row[label])).ToList();
    if (nodes.Select(n => n.Id).Distinct().Count() != nodes.Count || nodes.Any(n => n.Id is "0" or "1")) throw new DomainException("IDs do CSV devem ser unicos e diferentes de 0/1.");
    var edges = new List<(string, string, string)>();
    if (parent >= 0) for (var i = 1; i < rows.Count; i++) if (parent < rows[i].Length && nodes.Any(n => n.Id == rows[i][parent])) edges.Add((rows[i][parent], nodes[i - 1].Id, ""));
    return Graph(nodes, edges);
  }
}

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

public sealed class MarkdownNativeTools(NativeConnectorServices services, NativeFileAccess files) : NativeConnectorToolSet("markitdown")
{
  public override IReadOnlyList<NativeMcpTool> Tools => CreateCatalog();
  public static IReadOnlyList<NativeMcpTool> CreateCatalog() => [new NativeMcpTool("convert_to_markdown",
    "Converte texto, HTML, CSV, PDF com texto, DOCX, PPTX e XLSX em Markdown usando bibliotecas .NET. Arquivos locais devem estar nos caminhos autorizados do projeto; HTTPS publico aceita ate 25 MB. Nao executa Python, OCR, scripts ou macros.",
    """{"type":"object","properties":{"uri":{"type":"string"},"url":{"type":"string"},"content":{"type":"string"},"fileName":{"type":"string"},"contentBase64":{"type":"string"}},"anyOf":[{"required":["uri"]},{"required":["url"]},{"required":["content"]},{"required":["contentBase64","fileName"]}]}""", ConnectorKey: "markitdown")];
  public override async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    if (!Handles(toolName)) throw new DomainException("Ferramenta de conversao desconhecida.");
    var session = await services.OpenAsync(Key, ct); var a = Arguments(arguments);
    var name = Text(a, "fileName") ?? "document.txt"; byte[] content;
    var address = Text(a, "uri", "url");
    if (Text(a, "contentBase64") is { } encoded) content = Convert.FromBase64String(encoded);
    else if (Text(a, "content") is { } text) content = Encoding.UTF8.GetBytes(text);
    else if (address is not null && Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == "https")
    {
      using var http = PublicDocumentDownload.CreateClient();
      using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
      response.EnsureSuccessStatusCode();
      content = await PublicDocumentDownload.ReadAsync(response.Content, 25 * 1024 * 1024, ct);
      name = Path.GetFileName(uri.AbsolutePath);
      if (response.Content.Headers.ContentType?.MediaType?.Contains("html") == true) name += ".html";
    }
    else
    {
      var path = await files.AuthorizeAsync(session, address ?? throw new DomainException("Informe uri, content ou contentBase64."), ct);
      content = await File.ReadAllBytesAsync(path, ct); name = Path.GetFileName(path);
    }
    if (content.Length > 25 * 1024 * 1024) throw new DomainException("Documento excede 25 MB.");
    var markdown = ConvertDocument(content, Path.GetExtension(name).ToLowerInvariant());
    return JsonSerializer.Serialize(new { fileName = Path.GetFileNameWithoutExtension(name) + ".md", markdown });
  }

  internal static string ConvertDocument(byte[] content, string extension)
  {
    if (extension == ".pdf")
    {
      using var pdf = PdfDocument.Open(content);
      var text = string.Join("\n\n", pdf.GetPages().Select(p => "## Pagina " + p.Number + "\n\n" + ContentOrderTextExtractor.GetText(p)));
      if (pdf.GetPages().All(p => p.Letters.Count == 0)) throw new DomainException("PDF sem camada de texto. OCR nao esta disponivel nesta ferramenta.");
      return text;
    }
    if (extension is ".docx" or ".pptx" or ".xlsx") return Office(content, extension);
    var plain = Encoding.UTF8.GetString(content).TrimStart('\uFEFF');
    if (extension is ".html" or ".htm") return Html(plain);
    if (extension is ".txt" or ".md" or ".json" or ".xml" or ".log" or ".csv" or "") return plain;
    throw new DomainException("Formato nao suportado. Use PDF com texto, DOCX, PPTX, XLSX, HTML, CSV ou texto.");
  }
  internal static string Html(string html)
  {
    var document = new HtmlParser().ParseDocument(html);
    foreach (var node in document.QuerySelectorAll("script,style,noscript,nav,footer")) node.Remove();
    return string.Concat((document.Body ?? document.DocumentElement).ChildNodes.Select(Render)).Trim();
  }
  private static string Render(INode node)
  {
    if (node is IText text) return text.Data;
    if (node is not IElement element) return "";
    var inner = string.Concat(element.ChildNodes.Select(Render));
    return element.TagName switch {
      "H1" => "\n\n# " + inner.Trim() + "\n\n", "H2" => "\n\n## " + inner.Trim() + "\n\n", "H3" => "\n\n### " + inner.Trim() + "\n\n",
      "P" or "DIV" or "SECTION" or "ARTICLE" => "\n\n" + inner.Trim() + "\n\n", "BR" => "\n", "LI" => "\n- " + inner.Trim(),
      "STRONG" or "B" => "**" + inner + "**", "EM" or "I" => "*" + inner + "*", "CODE" => "`" + element.TextContent + "`",
      "PRE" => "\n\n```\n" + element.TextContent + "\n```\n\n", "A" => "[" + inner + "](" + element.GetAttribute("href") + ")",
      "TR" => "\n| " + string.Join(" | ", element.Children.Select(x => x.TextContent.Replace("|", "\\|"))) + " |", _ => inner };
  }
  private static string Office(byte[] bytes, string extension)
  {
    using var stream = new MemoryStream(bytes); using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
    if (zip.Entries.Sum(e => e.Length) > 100 * 1024 * 1024) throw new DomainException("Documento descompactado excede 100 MB.");
    XDocument Read(ZipArchiveEntry entry)
    {
      using var input = entry.Open(); using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 25_000_000 });
      return XDocument.Load(reader);
    }
    if (extension == ".docx")
    {
      var document = Read(zip.GetEntry("word/document.xml") ?? throw new DomainException("DOCX invalido."));
      return string.Join("\n\n", document.Descendants().Where(n => n.Name.LocalName == "p").Select(p => string.Concat(p.Descendants().Where(n => n.Name.LocalName == "t").Select(n => n.Value))));
    }
    if (extension == ".pptx") return string.Join("\n\n", zip.Entries.Where(e => System.Text.RegularExpressions.Regex.IsMatch(e.FullName, @"^ppt/slides/slide\d+\.xml$")).OrderBy(e => e.FullName.Length).ThenBy(e => e.FullName)
      .Select((e, i) => "## Slide " + (i + 1) + "\n\n" + string.Join("\n", Read(e).Descendants().Where(n => n.Name.LocalName == "p").Select(n => string.Concat(n.Descendants().Where(t => t.Name.LocalName == "t").Select(t => t.Value))))));
    var shared = zip.GetEntry("xl/sharedStrings.xml") is { } strings ? Read(strings).Descendants().Where(n => n.Name.LocalName == "si").Select(n => string.Concat(n.Descendants().Where(t => t.Name.LocalName == "t").Select(t => t.Value))).ToArray() : [];
    return string.Join("\n\n", zip.Entries.Where(e => System.Text.RegularExpressions.Regex.IsMatch(e.FullName, @"^xl/worksheets/sheet\d+\.xml$")).Select(e =>
    {
      var rows = Read(e).Descendants().Where(n => n.Name.LocalName == "row").Select(row => {
        var cells = new List<string>();
        foreach (var cell in row.Elements().Where(n => n.Name.LocalName == "c")) {
        var reference = cell.Attribute("r")?.Value ?? ""; var column = 0;
        foreach (var letter in reference.TakeWhile(char.IsLetter)) column = checked(column * 26 + char.ToUpperInvariant(letter) - 'A' + 1);
        if (column > 16384) throw new DomainException("Coluna XLSX invalida.");
        if (column == 0) column = cells.Count + 1;
        while (cells.Count < column) cells.Add("");
        var value = cell.Elements().FirstOrDefault(n => n.Name.LocalName == "v")?.Value ?? string.Concat(cell.Descendants().Where(n => n.Name.LocalName == "t").Select(n => n.Value));
        cells[column - 1] = cell.Attribute("t")?.Value == "s" && int.TryParse(value, out var i) && i >= 0 && i < shared.Length ? shared[i] : value;
        }
        return cells.ToArray();
      }).ToArray();
      var width = rows.Length == 0 ? 0 : rows.Max(row => row.Length);
      rows = rows.Select(row => row.Concat(Enumerable.Repeat("", width - row.Length)).ToArray()).ToArray();
      var table = rows.Select(row => "| " + string.Join(" | ", row.Select(v => v.Replace("|", "\\|").Replace("\n", " "))) + " |").ToList();
      if (rows.Length > 0) table.Insert(1, "| " + string.Join(" | ", rows[0].Select(_ => "---")) + " |");
      return "## " + e.Name + "\n\n" + string.Join("\n", table);
    }));
  }
}

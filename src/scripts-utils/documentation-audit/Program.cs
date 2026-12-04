using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var root = Directory.GetCurrentDirectory();
if (args.Contains("--backend-inventory"))
{
  await BackendInventory.WriteAsync(root);
  return;
}
var productRoot = Path.GetFullPath(Path.Combine(root, "../hr-peoplebudget"));
var outputIndex = Array.IndexOf(args, "--output");
var output = outputIndex >= 0 && outputIndex + 1 < args.Length ? args[outputIndex + 1] : "storage/documentation-audit";
var revision = DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "obj", ".git", "node_modules", "TestResults", "dist" };
var repositories = new[] { "hr-peoplebudget-library", "hr-peoplebudget-management", "hr-peoplebudget-worker", "hr-peoplebudget-worker-formulator", "hr-peoplebudget-worker-product", "hr-peoplebudget-migrations" };
var types = new List<TypeInfo>();
var collections = new List<CollectionInfo>();
var endpoints = new List<EndpointInfo>();
var enums = new List<(string Name, string Source, int Line, List<string> Values)>();
var sourceRoots = repositories.Select(repo => (Name: repo, Path: Path.Combine(productRoot, repo)))
  .Append((Name: "workflow-ai", Path: Path.Combine(root, "src/backend")));
foreach (var sourceRoot in sourceRoots)
{
  if (!Directory.Exists(sourceRoot.Path)) throw new DirectoryNotFoundException($"Repositorio nao encontrado: {sourceRoot.Name}");
  foreach (var file in Files(sourceRoot.Path))
  {
    if (file.Split(Path.DirectorySeparatorChar).Any(p => p.Contains("Test", StringComparison.OrdinalIgnoreCase))) continue;
    var text = File.ReadAllText(file);
    var tree = CSharpSyntaxTree.ParseText(text);
    var syntax = tree.GetRoot();
    var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
    var getCollections = new Dictionary<(string Variable, string Method), (string Name, string Database)>();
    foreach (var variable in syntax.DescendantNodes().OfType<VariableDeclaratorSyntax>())
    {
      var invocation = variable.Initializer?.Value as InvocationExpressionSyntax;
      if (invocation?.Expression is not MemberAccessExpressionSyntax call || call.Name.Identifier.ValueText != "GetCollection") continue;
      var argument = invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression;
      var name = argument is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
        ? literal.Token.ValueText : argument is InvocationExpressionSyntax nameofCall && nameofCall.Expression.ToString() == "nameof"
          ? nameofCall.ArgumentList.Arguments.FirstOrDefault()?.ToString().Split('.').Last() : null;
      if (name is null) continue;
      var method = variable.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText ?? "";
      var database = method == "InitializePeoplebudgetDatabase" ? "controle" : method == "InitializeTenantDatabase" ? "tenant" : "nao determinado";
      getCollections[(variable.Identifier.ValueText, method)] = (name, database);
      collections.Add(new(name, database, relative, Line(variable), []));
    }
    foreach (var statement in syntax.DescendantNodes().OfType<ExpressionStatementSyntax>())
    {
      var body = statement.ToString();
      foreach (var entry in getCollections)
      {
        if (!body.Contains(entry.Key.Variable + ".Indexes.") || statement.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText != entry.Key.Method) continue;
        var collection = collections.Last(c => c.Name == entry.Value.Name && c.Database == entry.Value.Database && c.Source == relative);
        foreach (var creation in statement.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Where(n => n.Type.ToString().StartsWith("CreateIndexModel")))
          collection.Indexes.Add(Compact(creation.ToString()));
      }
    }
    if (sourceRoot.Name != "workflow-ai")
      foreach (var declaration in syntax.DescendantNodes().OfType<EnumDeclarationSyntax>())
        enums.Add((declaration.Identifier.ValueText, relative, Line(declaration), declaration.Members.Select(m => m.Identifier.ValueText + (m.EqualsValue is null ? " (valor implicito na sequencia C#)" : " = " + m.EqualsValue.Value)).ToList()));
    foreach (var declaration in syntax.DescendantNodes().OfType<TypeDeclarationSyntax>())
    {
      var ns = declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";
      var properties = declaration.Members.OfType<PropertyDeclarationSyntax>()
        .Where(p => p.Modifiers.Any(SyntaxKind.PublicKeyword) && !p.Modifiers.Any(SyntaxKind.StaticKeyword))
        .Select(p => new PropertyInfo(p.Identifier.ValueText, p.Type.ToString(),
          p.AttributeLists.ToString(), Summary(p), Line(p), p.AccessorList?.Accessors.Any(a => a.IsKind(SyntaxKind.SetAccessorDeclaration) || a.IsKind(SyntaxKind.InitAccessorDeclaration)) == true)).ToList();
      types.Add(new(declaration.Identifier.ValueText, ns, sourceRoot.Name, relative, Line(declaration),
        declaration.BaseList?.Types.Select(t => t.Type.ToString()).ToList() ?? [], properties, Summary(declaration)));
      if (sourceRoot.Name != "workflow-ai" || !declaration.Identifier.ValueText.EndsWith("Controller")) continue;
      var controllerRoute = AttributeValue(declaration.AttributeLists, "Route") ?? "";
      foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
      {
        foreach (var attribute in method.AttributeLists.SelectMany(a => a.Attributes).Where(a => a.Name.ToString().StartsWith("Http")))
        {
          var route = attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax routeLiteral ? routeLiteral.Token.ValueText : "";
          endpoints.Add(new(attribute.Name.ToString()[4..].ToUpperInvariant(), controllerRoute.Replace("[controller]", declaration.Identifier.ValueText.Replace("Controller", "")) + (route.Length > 0 ? "/" + route : ""), method.Identifier.ValueText, relative, Line(method), Summary(method)));
        }
      }
    }
  }
}
Directory.CreateDirectory(output);
Write(Path.Combine(output, "source-inventory.json"), JsonSerializer.Serialize(new { Types = types, Collections = collections, Endpoints = endpoints }, new JsonSerializerOptions { WriteIndented = true }));
var productCollections = collections.Where(c => c.Source.EndsWith("/Indexes/MongoIndexCreation.cs")).GroupBy(c => (c.Name, c.Database)).Select(g => g.First()).OrderBy(c => c.Database).ThenBy(c => c.Name).ToList();
var catalog = new StringBuilder("# Catalogo auditado de colecoes do produto\n\nRevisao: " + revision + ". Extraido do codigo atual com Roslyn. Fonte autoritativa de nomes e indices: MongoIndexCreation.cs. Os indices abaixo sao declaracoes em codigo, nao comprovacao de que foram aplicados em um ambiente.\n\n| Colecao | Database | Entidades encontradas | Propriedades publicas proprias | Indices declarados |\n|---|---|---|---|---|\n");
foreach (var collection in productCollections)
{
  var entities = Entities(collection.Name).ToList();
  catalog.AppendLine($"| `{collection.Name}` | {collection.Database} | {string.Join(", ", entities.Select(t => $"`{t.Namespace}.{t.Name}`"))} | {entities.Sum(t => t.Properties.Count)} | {collection.Indexes.Count} |");
}
catalog.AppendLine("\n## Cobertura e limites\n\nColecoes sem entidade encontrada mantem somente os fatos visiveis nos indices. Classes historicas podem herdar campos da entidade principal. O levantamento nao consulta dados de clientes nem deduz regras de negocio pelo nome dos campos.\n\n- [Dicionario por entidade](05-campos-e-indices-auditados.md)\n- [Guia funcional](README.md)\n");
Write("docs/peoplebudget/database/02-catalogo-collections.md", catalog.ToString());
var fields = new StringBuilder("# Campos e indices auditados no codigo\n\nRevisao: " + revision + ". Tipos sao os tipos C# declarados; a representacao BSON depende dos atributos e class maps. Propriedades marcadas com BsonIgnore sao identificadas como nao persistidas. Heranca e registrada explicitamente. Campos sem comentario XML permanecem sem descricao de negocio confirmada.\n\n");
foreach (var collection in productCollections)
{
  fields.AppendLine($"## {collection.Name}\n\nDatabase: {collection.Database}. Fonte dos indices: `{collection.Source}:{collection.Line}`.\n");
  foreach (var entity in Entities(collection.Name))
  {
    fields.AppendLine($"### {entity.Namespace}.{entity.Name}\n\nFonte: `{entity.Source}:{entity.Line}`. Bases: {string.Join(", ", entity.Bases.Select(b => $"`{b}`"))}.\n\n{entity.Summary}\n\n| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |\n|---|---|---|---|---|\n");
    foreach (var property in entity.Properties)
      fields.AppendLine($"| `{property.Name}` | `{Escape(property.Type)}` | {Escape(property.Attributes)} | {Escape(property.Summary)} | {property.Line} |");
    AppendBases(entity, new HashSet<string>(), 0);
  }
  if (!Entities(collection.Name).Any()) fields.AppendLine("Entidade nao localizada nos repositorios auditados; nao inferir o formato dos documentos.\n");
  fields.AppendLine("### Indices declarados\n");
  foreach (var index in collection.Indexes) fields.AppendLine($"```csharp\n{index}\n```\n");
}
fields.AppendLine("## Entidades auxiliares e sem declaracao de indice\n\nEstas classes foram encontradas em pastas Entities, mas nao possuem nome homonimo no criador de indices. Podem representar documentos, subdocumentos ou estruturas de apoio. Confirme o repositorio e o serializer antes de trata-las como colecoes.\n");
foreach (var entity in types.Where(t => t.Repository != "workflow-ai" && t.Source.Contains("/Entities/", StringComparison.OrdinalIgnoreCase) && !productCollections.Any(c => c.Name == t.Name)).OrderBy(t => t.Name).ThenBy(t => t.Source))
{
  fields.AppendLine($"### {entity.Namespace}.{entity.Name}\n\nFonte: `{entity.Source}:{entity.Line}`. Bases: {string.Join(", ", entity.Bases)}.\n\n| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |\n|---|---|---|---|---|\n");
  foreach (var property in entity.Properties)
    fields.AppendLine($"| `{property.Name}` | `{Escape(property.Type)}` | {Escape(property.Attributes)} | {Escape(property.Summary)} | {property.Line} |");
  AppendBases(entity, new HashSet<string>(), 0);
}
Write("docs/peoplebudget/database/05-campos-e-indices-auditados.md", fields.ToString());
var api = new StringBuilder("# Catalogo de endpoints do Workflow AI\n\nRevisao: " + revision + ". Inventario dos atributos Route e Http dos controllers da API e do RAG. A autorizacao efetiva tambem depende dos filtros, policies, middleware e validacoes dos handlers. Consultar a documentacao tecnica para os fluxos.\n\n| Metodo | Rota declarada | Acao | Fonte |\n|---|---|---|---|\n");
foreach (var endpoint in endpoints.OrderBy(e => e.Route).ThenBy(e => e.Verb)) api.AppendLine($"| {endpoint.Verb} | `{endpoint.Route}` | `{endpoint.Action}` | `{endpoint.Source}:{endpoint.Line}` |");
Write("docs/documentacao-tecnica/catalogo-de-endpoints.md", api.ToString());
var enumDoc = new StringBuilder("# Enumeradores do produto no codigo atual\n\nRevisao: " + revision + ". Valores explicitos sao transcritos da declaracao C#. Valores implicitos seguem a sequencia da linguagem. O armazenamento BSON deve ser confirmado nos serializers antes de usar estes valores em uma consulta. Nomes iguais em fontes diferentes nao sao mesclados.\n\n");
foreach (var item in enums.OrderBy(e => e.Name).ThenBy(e => e.Source))
  enumDoc.AppendLine($"## {item.Name}\n\nFonte: `{item.Source}:{item.Line}`.\n\n```csharp\n{string.Join(",\n", item.Values)}\n```\n");
Write("docs/peoplebudget/database/06-enumeradores-auditados.md", enumDoc.ToString());
Console.WriteLine(JsonSerializer.Serialize(new { Enumerators = enums.Count, Types = types.Count, Collections = productCollections.Count, TenantCollections = productCollections.Count(c => c.Database == "tenant"), ControlCollections = productCollections.Count(c => c.Database == "controle"), WithoutEntity = productCollections.Where(c => !Entities(c.Name).Any()).Select(c => c.Name), Endpoints = endpoints.Count }));

IEnumerable<string> Files(string directory)
{
  foreach (var subdirectory in Directory.EnumerateDirectories(directory))
    if (!ignored.Contains(Path.GetFileName(subdirectory))) foreach (var file in Files(subdirectory)) yield return file;
  foreach (var file in Directory.EnumerateFiles(directory, "*.cs")) yield return file;
}
IEnumerable<TypeInfo> Entities(string name) => types.Where(t => t.Repository != "workflow-ai" && t.Name == name && t.Source.Contains("/Entities/", StringComparison.OrdinalIgnoreCase));
void AppendBases(TypeInfo entity, HashSet<string> visited, int depth)
{
  if (depth > 5) return;
  foreach (var baseName in entity.Bases)
  {
    var simpleName = baseName.Split('<')[0].Split('.').Last();
    if (!visited.Add(simpleName)) continue;
    var candidates = types.Where(t => t.Repository != "workflow-ai" && t.Name == simpleName).ToList();
    var parent = candidates.OrderByDescending(t => t.Repository == entity.Repository).ThenByDescending(t => entity.Namespace.StartsWith(t.Namespace)).FirstOrDefault();
    if (parent is null) continue;
    fields.AppendLine($"\nCampos herdados de `{baseName}` (`{parent.Source}:{parent.Line}`): " + string.Join(", ", parent.Properties.Select(p => $"`{p.Name}: {p.Type}`")) + ".\n");
    AppendBases(parent, visited, depth + 1);
  }
}
static string? AttributeValue(SyntaxList<AttributeListSyntax> lists, string name) => lists.SelectMany(l => l.Attributes).FirstOrDefault(a => a.Name.ToString() == name)?.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal ? literal.Token.ValueText : null;
static int Line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
static string Summary(SyntaxNode node)
{
  var trivia = node.GetLeadingTrivia().ToFullString();
  var summary = Regex.Match(trivia, @"<summary>(.*?)</summary>", RegexOptions.Singleline).Groups[1].Value;
  return Ascii(Compact(System.Net.WebUtility.HtmlDecode(Regex.Replace(summary, @"<[^>]+>|///", " "))));
}
static string Compact(string value) => Regex.Replace(value, @"\s+", " ").Trim();
static string Escape(string value) => value.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
static string Ascii(string value) => string.Concat(value.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).Normalize(NormalizationForm.FormC);
static void Write(string path, string content) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, content.TrimEnd() + "\n", new UTF8Encoding(false)); }

record PropertyInfo(string Name, string Type, string Attributes, string Summary, int Line, bool HasSetter);
record TypeInfo(string Name, string Namespace, string Repository, string Source, int Line, List<string> Bases, List<PropertyInfo> Properties, string Summary);
record CollectionInfo(string Name, string Database, string Source, int Line, List<string> Indexes);
record EndpointInfo(string Verb, string Route, string Action, string Source, int Line, string Summary);

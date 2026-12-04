using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class BackendInventory
{
  public static async Task WriteAsync(string root)
  {
    var types = new List<object>();
    var registrations = new List<object>();
    var hostFiles = new List<object>();
    foreach (var project in Directory.GetDirectories(Path.Combine(root, "src/backend")).Order())
    {
      if (!Directory.GetFiles(project, "*.csproj").Any()) continue;
      foreach (var file in Files(project))
      {
        var source = Path.GetRelativePath(root, file).Replace('\\', '/');
        var tree = CSharpSyntaxTree.ParseText(await File.ReadAllTextAsync(file));
        var syntax = tree.GetRoot();
        var projectName = Path.GetFileName(project);
        if (Path.GetFileName(file) == "Program.cs") hostFiles.Add(new { Project = projectName, Source = source, Lines = tree.GetText().Lines.Count });
        foreach (var call in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
          if (call.Expression is not MemberAccessExpressionSyntax expression) continue;
          if (expression.Name.Identifier.ValueText is not ("AddScoped" or "AddSingleton" or "AddTransient")) continue;
          registrations.Add(new { Lifetime = expression.Name.Identifier.ValueText, Types = expression.Name is GenericNameSyntax generic ? generic.TypeArgumentList.Arguments.Select(a => a.ToString()).ToArray() : [], Source = source, Line = Line(call) });
        }
        foreach (var node in syntax.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
          var declaration = node as TypeDeclarationSyntax;
          var properties = declaration?.Members.OfType<PropertyDeclarationSyntax>().Select(p => new
          {
            Name = p.Identifier.ValueText, Type = p.Type.ToString(), Modifiers = p.Modifiers.ToString(),
            Attributes = p.AttributeLists.ToString(), Documentation = Documentation(p),
            Accessors = p.AccessorList?.ToString() ?? "expressao", Line = Line(p)
          }).ToArray();
          var methods = declaration?.Members.OfType<MethodDeclarationSyntax>().Select(m => new
          {
            Name = m.Identifier.ValueText, ReturnType = m.ReturnType.ToString(), Modifiers = m.Modifiers.ToString(),
            Signature = Compact($"{m.Modifiers} {m.ReturnType} {m.Identifier}{m.TypeParameterList}{SafeParameters(m.ParameterList)}"),
            Parameters = Parameters(m.ParameterList), Attributes = m.AttributeLists.ToString(), Documentation = Documentation(m),
            Calls = Calls(m), Conditions = m.DescendantNodes().OfType<IfStatementSyntax>().Select(i => Compact(i.Condition.ToString())).Distinct().ToArray(),
            Throws = m.DescendantNodes().OfType<ThrowStatementSyntax>().Select(t => Compact(t.Expression?.ToString() ?? "relanca excecao")).Distinct().ToArray(),
            Line = Line(m), EndLine = m.GetLocation().GetLineSpan().EndLinePosition.Line + 1
          }).ToArray();
          var constructors = declaration?.Members.OfType<ConstructorDeclarationSyntax>().Select(c => new
          {
            Signature = Compact(c.Identifier + SafeParameters(c.ParameterList)), Parameters = Parameters(c.ParameterList), Documentation = Documentation(c), Line = Line(c)
          }).ToArray();
          var collections = node.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(i => i.Expression is MemberAccessExpressionSyntax a && a.Name.Identifier.ValueText == "GetCollection")
            .Select(i => i.ArgumentList.Arguments.FirstOrDefault()?.Expression).OfType<LiteralExpressionSyntax>().Where(l => l.IsKind(SyntaxKind.StringLiteralExpression)).Select(l => l.Token.ValueText).Distinct().ToArray();
          var references = node.DescendantNodes().OfType<IdentifierNameSyntax>().Select(n => n.Identifier.ValueText).Distinct().ToArray();
          types.Add(new
          {
            Name = node.Identifier.ValueText,
            Namespace = string.Join(".", node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString())),
            Container = string.Join(".", node.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(n => n.Identifier.ValueText)),
            Project = projectName, Source = source, Line = Line(node), EndLine = node.GetLocation().GetLineSpan().EndLinePosition.Line + 1,
            Kind = node.Kind().ToString(), Modifiers = node.Modifiers.ToString(), Bases = node.BaseList?.Types.Select(t => t.Type.ToString()).ToArray() ?? [],
            Documentation = Documentation(node), Attributes = node.AttributeLists.ToString(), PrimaryParameters = declaration?.ParameterList is { } primary ? Parameters(primary) : [],
            Properties = properties, Constructors = constructors, Methods = methods, Collections = collections, References = references,
            EnumValues = node is EnumDeclarationSyntax enumeration ? enumeration.Members.Select(m => new { Name = m.Identifier.ValueText, Value = m.EqualsValue?.Value.ToString(), Documentation = Documentation(m) }).ToArray() : null
          });
        }
      }
    }
    var output = Path.Combine(root, "storage/documentation-html/backend-inventory.json");
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { Types = types, Registrations = registrations, Hosts = hostFiles }, new JsonSerializerOptions { WriteIndented = true }), new System.Text.UTF8Encoding(false));
    Console.WriteLine($"Inventario tecnico: {types.Count} tipos, {registrations.Count} registros DI e {hostFiles.Count} pontos de entrada.");
  }

  private static IEnumerable<string> Files(string directory)
  {
    foreach (var file in Directory.GetFiles(directory, "*.cs")) yield return file;
    foreach (var child in Directory.GetDirectories(directory))
      if (Path.GetFileName(child) is not ("bin" or "obj" or "node_modules" or ".git"))
        foreach (var file in Files(child)) yield return file;
  }

  private static object[] Parameters(ParameterListSyntax parameters) => parameters.Parameters.Select(p => (object)new
  {
    Name = p.Identifier.ValueText, Type = p.Type?.ToString() ?? "inferido", Modifiers = p.Modifiers.ToString(),
    Default = Regex.IsMatch(p.Identifier.ValueText, "token|password|secret|key", RegexOptions.IgnoreCase) ? null : p.Default?.Value.ToString()
  }).ToArray();
  private static string SafeParameters(ParameterListSyntax parameters) => "(" + string.Join(", ", parameters.Parameters.Select(p => $"{p.Modifiers} {p.Type} {p.Identifier}".Trim())) + ")";
  private static string[] Calls(SyntaxNode node) => node.DescendantNodes().OfType<InvocationExpressionSyntax>()
    .Select(i => Compact(i.Expression.ToString())).Distinct().ToArray();
  private static int Line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
  private static string Compact(string text) => Regex.Replace(text, @"\s+", " ").Trim();
  private static string Documentation(SyntaxNode node) => string.Join("\n", node.GetLeadingTrivia().Select(t => t.ToString())
    .Where(t => t.Contains("<summary>") || t.Contains("<param") || t.Contains("<returns>") || t.Contains("<remarks>")));
}

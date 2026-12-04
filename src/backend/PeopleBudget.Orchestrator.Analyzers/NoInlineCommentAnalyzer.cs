using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace PeopleBudget.Orchestrator.Analyzers;

/// <summary>
/// PB0001: proibe comentario inline (<c>//</c> e <c>/* ... */</c>) em codigo C#.
/// O unico comentario permitido e o XML doc (<c>///</c> e <c>/** ... */</c>).
/// Espelha o hook <c>no_inline_comments</c> (feedback rapido do agente), mas vale
/// para TODO autor no build, IDE e CI — esta e a garantia real da convencao
/// "Nenhum comentario inline".
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NoInlineCommentAnalyzer : DiagnosticAnalyzer
{
  /// <summary>Id do diagnostico, controlado por <c>.editorconfig</c>
  /// (<c>dotnet_diagnostic.PB0001.severity</c>).</summary>
  public const string DiagnosticId = "PB0001";

  private static readonly DiagnosticDescriptor Rule = new(
    id: DiagnosticId,
    title: "Comentario inline proibido",
    messageFormat: "Comentario inline proibido ({0}); use apenas /// (XML doc) ou remova",
    category: "Style",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true,
    description: "O projeto nao permite comentario inline. O unico comentario permitido "
      + "e o XML doc (/// ou /** */).");

  public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
    => ImmutableArray.Create(Rule);

  public override void Initialize(AnalysisContext context)
  {
    context.EnableConcurrentExecution();
    context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
    context.RegisterSyntaxTreeAction(AnalyzeTree);
  }

  private static void AnalyzeTree(SyntaxTreeAnalysisContext context)
  {
    var root = context.Tree.GetRoot(context.CancellationToken);
    foreach (var trivia in root.DescendantTrivia())
    {
      var kind = trivia.Kind();

      if (kind == SyntaxKind.SingleLineCommentTrivia && !IsXmlDocSingleLine(trivia.ToString()))
      {
        Report(context, trivia, "//");
      }
      else if (kind == SyntaxKind.MultiLineCommentTrivia && !IsXmlDocMultiLine(trivia.ToString()))
      {
        Report(context, trivia, "/* */");
      }
    }
  }

  /// <summary>Trata <c>///</c> como XML doc mesmo quando o build usa
  /// DocumentationMode.None (nesse modo o Roslyn classifica <c>///</c> como
  /// SingleLineCommentTrivia). <c>////</c> continua sendo comentario comum.</summary>
  private static bool IsXmlDocSingleLine(string text)
    => text.StartsWith("///", StringComparison.Ordinal)
      && (text.Length < 4 || text[3] != '/');

  /// <summary>Trata <c>/** ... */</c> como XML doc; <c>/**/</c> (vazio) continua
  /// sendo comentario comum.</summary>
  private static bool IsXmlDocMultiLine(string text)
    => text.StartsWith("/**", StringComparison.Ordinal)
      && !text.StartsWith("/**/", StringComparison.Ordinal);

  private static void Report(SyntaxTreeAnalysisContext context, SyntaxTrivia trivia, string label)
    => context.ReportDiagnostic(Diagnostic.Create(Rule, trivia.GetLocation(), label));
}

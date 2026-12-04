using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

public class NoInlineCommentRuleTests
{
  [Theory]
  [InlineData("README.md")]
  [InlineData("settings.json")]
  [InlineData("script.ts")]
  [InlineData("style.css")]
  public void Evaluate_NonCSharpFile_Allows(string path)
  {
    var decision = NoInlineCommentRule.Evaluate(path, "var x = 1; // nope");

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Theory]
  [InlineData("")]
  [InlineData(null)]
  public void Evaluate_EmptyText_Allows(string? text)
  {
    var decision = NoInlineCommentRule.Evaluate("A.cs", text ?? string.Empty);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void Evaluate_LineComment_Blocks()
  {
    var decision = NoInlineCommentRule.Evaluate("A.cs", "var x = 1; // set x");

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("no_inline_comments", decision.Message);
    Assert.Contains("A.cs", decision.Message);
  }

  [Fact]
  public void Evaluate_BlockComment_Blocks()
  {
    var decision = NoInlineCommentRule.Evaluate("A.cs", "var x = /* inline */ 1;");

    Assert.Equal(EHookAction.Block, decision.Action);
  }

  [Fact]
  public void Evaluate_XmlDocSingleLine_Allows()
  {
    var decision = NoInlineCommentRule.Evaluate("A.cs", "/// <summary>Ok.</summary>\npublic int X;");

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void Evaluate_XmlDocBlock_Allows()
  {
    var decision = NoInlineCommentRule.Evaluate("A.cs", "/** <summary>Ok.</summary> */\npublic int X;");

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void Scan_QuadrupleSlash_IsBannedComment()
  {
    var hits = NoInlineCommentRule.ScanCommentLines("//// four slashes is a normal comment");

    Assert.Single(hits);
  }

  [Fact]
  public void Scan_EmptyBlock_IsBannedComment()
  {
    var hits = NoInlineCommentRule.ScanCommentLines("var x = 1; /**/");

    Assert.Single(hits);
  }

  [Fact]
  public void Scan_SlashesInsideRegularString_NotFlagged()
  {
    var hits = NoInlineCommentRule.ScanCommentLines("var url = \"https://example.com/a\";");

    Assert.Empty(hits);
  }

  [Fact]
  public void Scan_BlockOpenerInsideString_NotFlagged()
  {
    var hits = NoInlineCommentRule.ScanCommentLines("var s = \"a /* b */ c\";");

    Assert.Empty(hits);
  }

  [Fact]
  public void Scan_SlashesInsideVerbatimString_NotFlagged()
  {
    var hits = NoInlineCommentRule.ScanCommentLines("var p = @\"C:\\x // y\";");

    Assert.Empty(hits);
  }

  [Fact]
  public void Scan_SlashesInsideRawString_NotFlagged()
  {
    var raw = "var s = " + "\"\"\"" + " a // b /* c */ " + "\"\"\"" + ";";

    var hits = NoInlineCommentRule.ScanCommentLines(raw);

    Assert.Empty(hits);
  }

  [Fact]
  public void Scan_SlashInCharLiteral_NotFlagged()
  {
    var hits = NoInlineCommentRule.ScanCommentLines("var c = '/';");

    Assert.Empty(hits);
  }

  [Fact]
  public void Scan_DivisionOperator_NotFlagged()
  {
    var hits = NoInlineCommentRule.ScanCommentLines("var r = total / count;\nvar q = a /= b;");

    Assert.Empty(hits);
  }

  [Fact]
  public void Scan_ReportsOneBasedLineNumbers()
  {
    var text = "line1();\nline2(); // here\nline3();\n/* also */ line4();";

    var hits = NoInlineCommentRule.ScanCommentLines(text);

    Assert.Equal(new[] { 2, 4 }, hits);
  }

  [Fact]
  public void Scan_MultiLineBlockComment_CountsLinesForLaterHits()
  {
    var text = "a();\n/* spans\ntwo lines */\nb(); // tail";

    var hits = NoInlineCommentRule.ScanCommentLines(text);

    Assert.Equal(new[] { 2, 4 }, hits);
  }

  [Fact]
  public void Evaluate_ManyComments_ReportsCountAndTruncatesSample()
  {
    var lines = Enumerable.Range(1, 15).Select(i => $"stmt{i}(); // c{i}");
    var text = string.Join("\n", lines);

    var decision = NoInlineCommentRule.Evaluate("A.cs", text);

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("15", decision.Message);
    Assert.Contains("...", decision.Message);
  }
}

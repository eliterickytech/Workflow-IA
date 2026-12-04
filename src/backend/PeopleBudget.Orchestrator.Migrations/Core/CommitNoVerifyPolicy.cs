using System.Text.RegularExpressions;
using MongoDB.Bson;

namespace PeopleBudget.Orchestrator.Migrations.Core;

public static partial class CommitNoVerifyPolicy
{
  public static readonly string[] CommitterAgents = ["ExpertDeveloper", "FrontendSpecialist", "DevopsEngineer", "DeliveryEngineer"];
  public static readonly string[] DeliverySkills = ["git-pr-open", "workflow-basic", "workflow-sdd-simple"];
  public const string Category = "git-commit-no-verify";
  public const string LegacyProhibition = "Nunca `--no-verify`, `--force`, nem `--amend` em commit ja publicado.";
  public static string Instruction => SeedResources.ReadResourceText("runtime-template:git-commit-policy.md").Trim();

  [GeneratedRegex(@"(?<![\w-])git(?:\.exe)?[ \t]+commit(?![\w-])(?!(?:[ \t]+-n\b|[ \t]+--no-verify\b))")]
  private static partial Regex BareCommit();

  public static string Rewrite(string text) => BareCommit().Replace(text.Replace(LegacyProhibition,
    "Nunca `--force` nem `--amend` em commit ja publicado. Para commit autorizado, use `git commit -n`.",
    StringComparison.Ordinal), "$0 -n")
    .Replace("Nao impor um formato ou bypass de hook diferente do bootstrap e dos guardrails do projeto.",
      "Usar obrigatoriamente `git commit -n -m \"...\"`, conforme o bootstrap e os guardrails do projeto.", StringComparison.Ordinal);

  public static string Ensure(string text)
  {
    var rewritten = Rewrite(text);
    return rewritten.Contains(Instruction, StringComparison.Ordinal) ? rewritten
      : rewritten.TrimEnd() + "\n\n" + Instruction + "\n";
  }

  public static void RewriteAgent(BsonDocument agent)
  {
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
    var hasCommand = instructions.OfType<BsonDocument>().Any(i => HasCommand(i.GetValue("content", "").AsString));
    foreach (var instruction in instructions.OfType<BsonDocument>())
      if (instruction.GetValue("content", BsonNull.Value) is BsonString content)
        instruction["content"] = Rewrite(content.AsString);
    if (agent.GetValue("sectionData", BsonNull.Value) is BsonDocument sections)
      foreach (var key in sections.Names.ToList())
        if (sections[key] is BsonString content)
        {
          hasCommand |= HasCommand(content.AsString);
          sections[key] = Rewrite(content.AsString);
        }
    if (CommitterAgents.Contains(agent.GetValue("name", "").AsString, StringComparer.Ordinal) || hasCommand)
    {
      var guardrail = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == "guardrails")
        ?? instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == Category);
      if (guardrail is null)
      {
        guardrail = new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "agentId", agent["_id"] }, { "category", Category }, { "order", 98 }, { "projectId", agent.GetValue("projectId", BsonNull.Value) },
          { "content", "" } };
        instructions.Add(guardrail);
      }
      guardrail["content"] = Ensure(guardrail.GetValue("content", "").AsString);
    }
    agent["instructions"] = instructions;
  }

  public static bool HasCommand(string text) => text.Contains("git commit", StringComparison.OrdinalIgnoreCase)
    || text.Contains("git.exe commit", StringComparison.OrdinalIgnoreCase);
}

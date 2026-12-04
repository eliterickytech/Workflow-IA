using MongoDB.Bson;

namespace PeopleBudget.Orchestrator.Migrations.Core;

public static class MongoReviewApplicabilityPolicy
{
  public static string Instruction => SeedResources.ReadResourceText("runtime-template:mongo-review-applicability.md").Trim();
  public static string Rewrite(string text) => text
    .Replace("Revisao MongoDB e obrigatoria em TODA atividade Backend antes de qualquer commit.",
      "Revisao MongoDB e obrigatoria somente quando o diff alterar repositorios de acesso a dados ou consultas MongoDB.", StringComparison.Ordinal)
    .Replace("Mesmo sem impacto MongoDB, a chamada e obrigatoria e registra no-impact, sem ganho artificial de zero.",
      "Sem acesso a dados alterado, nao chame o especialista: registre a nao aplicabilidade no checklist.", StringComparison.Ordinal)
    .Replace("chamado pelo Backend antes de todo commit", "chamado quando o diff altera repositorios de acesso a dados ou consultas MongoDB", StringComparison.Ordinal)
    .Replace("O Backend chama voce em toda atividade antes do commit, inclusive quando nao ha consulta alterada.",
      "O implementador chama voce quando o diff altera repositorios de acesso a dados ou consultas MongoDB. Frontend e backend sem acesso a dados alterado dispensam essa chamada.", StringComparison.Ordinal)
    .Replace("Entrega Backend exige tambem mongo_review_check para cada repositorio, depois de preparar o index Git.",
      "Quando o diff alterar repositorios de acesso a dados ou consultas MongoDB, exija mongo_review_check depois de preparar o index Git.", StringComparison.Ordinal)
    .Replace("inclusive quando o resultado for sem impacto MongoDB.", "quando houver acesso a dados alterado.", StringComparison.Ordinal)
    .Replace("Sem impacto\nMongoDB, registre a triagem do especialista e notApplicable=true com justificativa;\nesse sinalizador nao dispensa a verificacao do parecer pelo sistema.",
      "Sem acesso a dados alterado, registre notApplicable=true com evidencia do diff;\nnao chame o especialista somente para liberar o checklist.", StringComparison.Ordinal);

  public static string Ensure(string text)
  {
    var rewritten = Rewrite(text);
    return rewritten.Contains(Instruction, StringComparison.Ordinal) ? rewritten
      : rewritten.TrimEnd() + "\n\n" + Instruction + "\n";
  }

  public static void RewriteAgent(BsonDocument agent)
  {
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
    foreach (var instruction in instructions)
      if (instruction.GetValue("content", BsonNull.Value) is BsonString content)
        instruction["content"] = Rewrite(content.AsString);
    var primary = instructions.FirstOrDefault(i => i.GetValue("content", "").AsString.Contains("Mongo", StringComparison.Ordinal));
    if (primary is not null) primary["content"] = Ensure(primary["content"].AsString);
    if (agent.GetValue("sectionData", BsonNull.Value) is BsonDocument sections)
      foreach (var key in sections.Names.ToList())
        if (sections[key] is BsonString content) sections[key] = Rewrite(content.AsString);
  }
}

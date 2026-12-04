using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Modelo <c>auto</c> como padrao do provider Copilot.
///
/// A CLI do Copilot aceita <c>--model auto</c> em qualquer plano ou politica de conta: ela
/// escolhe o modelo. Os nomes explicitos do catalogo (<c>gpt-5.4</c>, <c>claude-opus-4.8</c>...)
/// so valem para contas cujo plano libera aquele modelo, e quando o padrao do provider e um
/// nome que a conta logada na CLI nao tem, todo disparo pelo Copilot e recusado no preflight
/// desde o boot do worker. Com <c>auto</c> no catalogo e como padrao, o provider funciona com
/// qualquer conta; os nomes explicitos continuam disponiveis para o agente que os fixar.
///
/// Idempotente: so insere <c>auto</c> quando ausente, e so troca o padrao quando ele nao e
/// <c>auto</c>. Aplica a todo provider chamado <c>copilot</c>, compartilhado ou de projeto.
/// </summary>
public class M009_CopilotAutoModel : IMigration
{
  public string Version => "1.8.0";
  public string Name => "Copilot: modelo 'auto' no catalogo e como padrao do provider";

  private const string ProviderName = "copilot";
  private const string AutoModelName = "auto";
  private const string AutoDisplayName = "Automatico (o Copilot escolhe)";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var providers = context.Database.GetCollection<BsonDocument>("llm_providers");
    var copilots = await providers.Find(Builders<BsonDocument>.Filter.Eq("name", ProviderName)).ToListAsync();

    if (copilots.Count == 0)
    {
      Console.WriteLine("  [SKIP] nenhum provider 'copilot' cadastrado.");
      return;
    }

    foreach (var provider in copilots)
    {
      var models = provider.TryGetValue("models", out var raw) && raw.IsBsonArray
        ? raw.AsBsonArray
        : new BsonArray();

      var auto = models.OfType<BsonDocument>().FirstOrDefault(m =>
        string.Equals(m.GetValue("name", BsonNull.Value).ToString(), AutoModelName, StringComparison.OrdinalIgnoreCase));

      if (auto is null)
      {
        auto = new BsonDocument
        {
          { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "aiProviderId", provider["_id"] },
          { "name", AutoModelName },
          { "displayName", AutoDisplayName },
          { "capabilities", new BsonArray() },
          { "maxTokens", BsonNull.Value },
          { "isDefault", true },
          { "isEnabled", true },
          { "inputCostPer1MUsd", BsonNull.Value },
          { "outputCostPer1MUsd", BsonNull.Value },
        };
        models.Insert(0, auto);
      }

      foreach (var model in models.OfType<BsonDocument>())
      {
        var isAuto = ReferenceEquals(model, auto);
        model["isDefault"] = isAuto;
        if (isAuto) model["isEnabled"] = true;
      }

      await providers.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", provider["_id"]),
        Builders<BsonDocument>.Update.Set("models", models));

      var scope = provider.GetValue("projectId", BsonNull.Value).IsBsonNull ? "compartilhado" : "de projeto";
      Console.WriteLine($"  [OK] provider copilot ({scope}): '{AutoModelName}' presente e definido como padrao ({models.Count} modelos).");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o padrao anterior nao e restaurado: escolha o modelo padrao no Portal.");
    return Task.CompletedTask;
  }
}

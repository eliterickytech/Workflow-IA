using MongoDB.Bson;
using MongoDB.Bson.IO;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

/// <summary>
/// Definicao do script antes de gravar. Os scripts convertidos que a M062 carrega passam pelas
/// mesmas regras do Portal: o seed nao pode nascer com um script que a tela recusaria.
/// </summary>
public class DbScriptValidatorTests
{
  private static DbScriptInput Read(params DbScriptStep[] steps) => new(
    "simulation-management.teste", "Teste", null, "SimulationManagement", true,
    [DbScriptCapabilities.Read, DbScriptCapabilities.Extraction], [DbScriptEnvironments.Dev],
    [new DbScriptParameter("BudgetCycleId", DbScriptParameterTypes.Guid, true, null, null)], steps);

  private static DbScriptStep Aggregate(string pipeline) => new("passo", DbScriptStepKinds.Aggregate, "SimulationManagement", pipeline, null, null, null);

  [Fact]
  public void Validate_ScriptDeLeituraValido_ShouldPassar()
    => Assert.Empty(DbScriptValidator.Validate(Read(Aggregate("""[{"$match":{"BudgetCycleId":{"$param":"BudgetCycleId"}}}]"""))));

  [Fact]
  public void Validate_PlaceholderNaoDeclarado_ShouldRecusar()
  {
    var errors = DbScriptValidator.Validate(Read(Aggregate(
      """[{"$match":{"BudgetCycleId":{"$param":"BudgetCycleId"},"CompanyGroupId":{"$param":"CompanyGroupId"}}}]""")));
    Assert.Contains(errors, e => e.Contains("CompanyGroupId") && e.Contains("nao foi declarado"));
  }

  [Fact]
  public void Validate_EstagioQueGrava_ShouldRecusar()
  {
    var errors = DbScriptValidator.Validate(Read(Aggregate(
      """[{"$match":{"BudgetCycleId":{"$param":"BudgetCycleId"}}},{"$out":"Copia"}]""")));
    Assert.Contains(errors, e => e.Contains("$out"));
  }

  [Fact]
  public void Validate_EscritaSemFiltro_ShouldRecusar()
  {
    var input = Read(Aggregate("""[{"$match":{"BudgetCycleId":{"$param":"BudgetCycleId"}}}]""")) with
    {
      Capabilities = [DbScriptCapabilities.Write],
      Steps =
      [
        Aggregate("""[{"$match":{"BudgetCycleId":{"$param":"BudgetCycleId"}}}]"""),
        new DbScriptStep("apagar", DbScriptStepKinds.DeleteMany, "SimulationManagement", null, "{}", null, null),
      ],
    };
    Assert.Contains(DbScriptValidator.Validate(input), e => e.Contains("colecao inteira"));
  }

  [Fact]
  public void Validate_EscritaSemCompetenciaWrite_ShouldRecusar()
  {
    var input = Read() with
    {
      Steps =
      [
        new DbScriptStep("apagar", DbScriptStepKinds.DeleteMany, "SimulationManagement", null,
          """{"BudgetCycleId":{"$param":"BudgetCycleId"}}""", null, null),
      ],
    };
    Assert.Contains(DbScriptValidator.Validate(input), e => e.Contains("'write'"));
  }

  [Fact]
  public void Validate_FromStepParaPassoInexistente_ShouldRecusar()
  {
    var input = Read(Aggregate("""[{"$match":{"BudgetCycleId":{"$param":"BudgetCycleId"}}}]""")) with
    {
      Capabilities = [DbScriptCapabilities.Write],
      Steps =
      [
        Aggregate("""[{"$match":{"BudgetCycleId":{"$param":"BudgetCycleId"}}}]"""),
        new DbScriptStep("apagar", DbScriptStepKinds.DeleteMany, "SimulationManagement", null,
          """{"_id":{"$in":{"$fromStep":"outro","field":"_id"}}}""", null, null),
      ],
    };
    Assert.Contains(DbScriptValidator.Validate(input), e => e.Contains("'outro'"));
  }

  [Fact]
  public void Validate_ScriptInativoSemPassos_ShouldPassar()
  {
    var input = Read() with { IsActive = false, Parameters = [] };
    Assert.Empty(DbScriptValidator.Validate(input));
  }

  /// <summary>Os convertidos que a M062 carrega precisam passar como se viessem do Portal.</summary>
  [Fact]
  public void Validate_DefinicoesConvertidasDoSeed_ShouldPassar()
  {
    var resources = typeof(M062_DbScripts).Assembly.GetManifestResourceNames()
      .Where(r => r.StartsWith("db-script-def:", StringComparison.Ordinal)).ToList();
    Assert.NotEmpty(resources);

    foreach (var resource in resources)
    {
      var def = BsonDocument.Parse(SeedResources.ReadResourceText(resource));
      var input = new DbScriptInput(
        "seed.teste", def["name"].AsString, def["description"].AsString, null, true,
        def["capabilities"].AsBsonArray.Select(v => v.AsString).ToList(),
        def["environments"].AsBsonArray.Select(v => v.AsString).ToList(),
        def["parameters"].AsBsonArray.OfType<BsonDocument>().Select(p => new DbScriptParameter(
          p["name"].AsString, p["type"].AsString, p["required"].AsBoolean, null, null)).ToList(),
        def["steps"].AsBsonArray.OfType<BsonDocument>().Select(s => new DbScriptStep(
          s["id"].AsString, s["kind"].AsString, s["collection"].AsString, Text(s, "pipeline"), Text(s, "filter"), Text(s, "update"),
          null)).ToList());

      Assert.True(DbScriptValidator.Validate(input).Count == 0,
        $"{resource}: {string.Join(" | ", DbScriptValidator.Validate(input))}");
    }
  }

  /// <summary>A M063 acha o registro carregado pela chave <c>categoria.slug</c>: o nome do arquivo
  /// convertido tem que ser o slug do arquivo legado, senao a conversao vira um script duplicado e o
  /// original fica inativo para sempre. Os dois modelos da M062 nasceram com nome proprio.</summary>
  [Fact]
  public void DefinicoesConvertidas_ApontamParaOLegadoComAMesmaChave()
  {
    var names = typeof(M062_DbScripts).Assembly.GetManifestResourceNames();
    var legacy = names.Where(r => r.StartsWith("db-script:", StringComparison.Ordinal))
      .Select(r => r["db-script:".Length..].Replace('\\', '/')).ToHashSet(StringComparer.Ordinal);
    var originals = new HashSet<string> { "lista-simulacao-gestor", "excluir-turnover-curve-empresas-diferentes" };
    var keys = new HashSet<string>(StringComparer.Ordinal);

    foreach (var resource in names.Where(r => r.StartsWith("db-script-def:", StringComparison.Ordinal)))
    {
      var slug = Path.GetFileNameWithoutExtension(resource["db-script-def:".Length..]);
      var path = BsonDocument.Parse(SeedResources.ReadResourceText(resource))["legacy"].AsString;
      Assert.True(legacy.Contains(path), $"{resource}: legado '{path}' nao existe em Seed/db-scripts.");
      if (!originals.Contains(slug))
      {
        var file = Path.GetFileName(path);
        var expected = M062_DbScripts.Slug(file.EndsWith(".js.js", StringComparison.Ordinal) ? file[..^3] : Path.GetFileNameWithoutExtension(file));
        Assert.True(expected == slug, $"{resource}: esperado '{expected}.json' para '{path}'.");
      }
      Assert.True(keys.Add(path), $"{resource}: legado '{path}' convertido mais de uma vez.");
    }
  }

  private static string? Text(BsonDocument step, string name)
    => step.GetValue(name, BsonNull.Value) is { IsBsonNull: false } value
      ? value.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson })
      : null;
}

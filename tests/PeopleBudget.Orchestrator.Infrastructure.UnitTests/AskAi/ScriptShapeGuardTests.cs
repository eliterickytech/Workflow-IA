using PeopleBudget.Orchestrator.Infrastructure.AskAi;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.AskAi;

/// <summary>
/// A propriedade sob teste: colar o script inteiro e mandar rodar nao pode APAGAR nada
/// (RIC-229, escopo reduzido em 08/08).
///
/// Update, insert e os estagios de gravacao da agregacao passam descomentados por decisao de
/// produto — o script e material de trabalho. So o delete fisico, irreversivel, exige
/// descomentar de proposito.
/// </summary>
public class ScriptShapeGuardTests
{
  private const string WellFormed = """
// PASSO 1 - DRY-RUN (so leitura, nao altera nada)
db.Employer.countDocuments({ Active: true, Cnpj: { $in: [null, ''] } })
db.Employer.find({ Active: true, Cnpj: { $in: [null, ''] } }, { Name: 1 }).limit(10)

// PASSO 2 - BACKUP
// db.Employer.find({ Active: true }).forEach(d => db._backup_Employer_20260806.insertOne(d))

// PASSO 3 - EXECUCAO
// db.Employer.updateMany({ Active: true }, { $set: { Active: false } })

// PASSO 4 - CONFERENCIA POS-EXECUCAO
// db.Employer.countDocuments({ Active: true })
""";

  [Fact]
  public void Inspect_ScriptNoFormato_ShouldAprovar()
    => Assert.True(ScriptShapeGuard.Inspect(WellFormed).Approved);

  [Fact]
  public void Inspect_SemDryRun_ShouldReprovar()
  {
    var script = """
// PASSO 3 - EXECUCAO
// db.Employer.deleteMany({ Active: false })
""";

    var verdict = ScriptShapeGuard.Inspect(script);

    Assert.False(verdict.Approved);
    Assert.Contains("dry-run", verdict.RejectionReason);
  }

  [Theory]
  [InlineData("db.Employer.deleteMany({ Active: false })")]
  [InlineData("db.Employer.deleteOne({ _id: 1 })")]
  [InlineData("db.Employer.DELETEMANY({})")]
  public void Inspect_ExclusaoDescomentada_ShouldReprovar(string deleteLine)
  {
    var script = $"db.Employer.find({{}}).limit(10)\n{deleteLine}";

    var verdict = ScriptShapeGuard.Inspect(script);

    Assert.False(verdict.Approved);
    Assert.Contains("EXCLUSAO", verdict.RejectionReason);
  }

  /// <summary>
  /// Escopo reduzido a pedido do produto (08/08): estas escritas passam descomentadas.
  /// Antes reprovavam, e o script correto voltava para o agente reescrever.
  /// </summary>
  [Theory]
  [InlineData("db.Employer.updateMany({ Active: true }, { $set: { Active: false } })")]
  [InlineData("db.Employer.insertOne({ Name: 'x' })")]
  [InlineData("db.Employer.bulkWrite([])")]
  [InlineData("db.Employer.drop()")]
  [InlineData("db.Employer.aggregate([{ $merge: 'Outra' }])")]
  [InlineData("db.Employer.aggregate([{ $out: 'Outra' }])")]
  public void Inspect_EscritaQueNaoApaga_ShouldAprovar(string writeLine)
  {
    var script = $"db.Employer.find({{}}).limit(10)\n{writeLine}";

    Assert.True(ScriptShapeGuard.Inspect(script).Approved);
  }

  /// <summary>
  /// O falso positivo que motivou a mudanca: <c>$mergeObjects</c> e operador de LEITURA, mas
  /// casava com o token <c>$merge</c> por substring e reprovava o script. E o padrao canonico
  /// para achatar um <c>$group</c> — quebrava exportacao legitima.
  /// </summary>
  [Theory]
  [InlineData("""db.Payroll.aggregate([{ $replaceRoot: { newRoot: { $mergeObjects: ["$_id", { Remuneration: "$Remuneration" }] } } }])""")]
  [InlineData("""db.Payroll.aggregate([{ $project: { total: "$output", saldo: "$outstanding" } }])""")]
  public void Inspect_OperadorDeLeituraComNomeParecido_ShouldAprovar(string readLine)
  {
    var script = $"db.Payroll.find({{}}).limit(10)\n{readLine}";

    Assert.True(ScriptShapeGuard.Inspect(script).Approved);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Inspect_ScriptVazio_ShouldReprovar(string? script)
    => Assert.False(ScriptShapeGuard.Inspect(script).Approved);

  /// <summary>Extracao tambem precisa do dry-run, mesmo sem nenhuma escrita.</summary>
  [Fact]
  public void Inspect_ExtracaoSoLeitura_ShouldAprovar()
    => Assert.True(ScriptShapeGuard.Inspect(
      "db.BudgetAllocation.find({ Active: true }).limit(10)").Approved);
}

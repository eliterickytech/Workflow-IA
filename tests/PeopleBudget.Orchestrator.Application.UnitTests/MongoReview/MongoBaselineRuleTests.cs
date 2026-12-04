using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Services.MongoReview;

namespace PeopleBudget.Orchestrator.Application.UnitTests.MongoReview;

/// <summary>Linha de base exigida pelo gate de entrega: parecer e antes/depois das consultas applied.</summary>
public class MongoBaselineRuleTests
{
  private static readonly DateTime T0 = new(2026, 10, 29, 12, 0, 0, DateTimeKind.Utc);
  private static readonly Dictionary<Guid, MongoReadCapture> None = [];

  private static MongoReviewRecord Review(string status = "completed", bool invoked = true, params MongoQueryReview[] queries)
    => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "RIC-282", "hr-management", "owner", T0,
      status, SpecialistInvoked: invoked, Queries: queries);

  private static MongoReadCapture Capture(string scenario = "ativos") => new(Guid.NewGuid(), Guid.NewGuid(), "q", "dev", "t",
    "Employee", scenario, "{}", T0, Enumerable.Repeat(10d, 9).ToArray(), 10, "d", 20, 100, true);

  [Fact]
  public void SemRevisao_ReviewMissing()
    => Assert.Equal(MongoBaselineState.ReviewMissing, MongoBaselineRule.Evaluate(null, None).State);

  [Theory]
  [InlineData("pending", true)]
  [InlineData("blocked", true)]
  [InlineData("completed", false)]
  public void ParecerPendenteOuNaoConfirmado_ReviewPending(string status, bool invoked)
    => Assert.Equal(MongoBaselineState.ReviewPending, MongoBaselineRule.Evaluate(Review(status, invoked), None).State);

  [Fact]
  public void SemImpacto_Libera()
    => Assert.Equal(MongoBaselineState.NoImpact, MongoBaselineRule.Evaluate(Review("no-impact"), None).State);

  [Fact]
  public void ConsultaNaoAplicada_NaoExigeCaptura()
  {
    var review = Review(queries: new MongoQueryReview("q", "Employee", "{}", "s", "r", "recommended"));
    Assert.Equal(MongoBaselineState.Complete, MongoBaselineRule.Evaluate(review, None).State);
  }

  [Fact]
  public void ConsultaAplicada_SemLinhaDeBase_PedeBeforeComNomeComoCenario()
  {
    var review = Review(queries: new MongoQueryReview("employee-active", "Employee", "{}", "s", "r", "applied"));
    var gap = Assert.Single(MongoBaselineRule.Evaluate(review, None).Queries);
    Assert.Equal(("before", "employee-active"), (gap.Missing, gap.Scenario));
  }

  [Fact]
  public void ConsultaAplicada_SoComAntes_PedeDepoisNoMesmoCenario()
  {
    var before = Capture("ativos-primeira-pagina");
    var review = Review(queries: new MongoQueryReview("q", "Employee", "{}", "s", "r", "applied", before.Id));
    var gap = Assert.Single(MongoBaselineRule.Evaluate(review, new Dictionary<Guid, MongoReadCapture> { [before.Id] = before }).Queries);
    Assert.Equal(("after", "ativos-primeira-pagina"), (gap.Missing, gap.Scenario));
  }

  [Theory]
  [InlineData(true, MongoBaselineState.Complete)]
  [InlineData(false, MongoBaselineState.Incomplete)]
  public void AntesEDepois_ExigemTrabalhoComparavel(bool comparable, string expected)
  {
    var before = Capture();
    var after = Capture();
    var work = new MongoWorkComparison(comparable, comparable ? "ok" : "nReturned diferente", 100, 10, comparable ? 90 : null,
      0, 10, null, "COLLSCAN", "IXSCAN", null, "ix");
    var review = Review(queries: new MongoQueryReview("q", "Employee", "{}", "s", "r", "applied", before.Id, after.Id,
      new MongoReviewComparison(false, "ruido", 10, 9, null, Work: work)));

    var status = MongoBaselineRule.Evaluate(review, new Dictionary<Guid, MongoReadCapture> { [before.Id] = before, [after.Id] = after });

    Assert.Equal(expected, status.State);
    if (!comparable) Assert.Equal("comparable", Assert.Single(status.Queries).Missing);
  }
}

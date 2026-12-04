using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.Application.UnitTests.MongoReview;

/// <summary>Coluna "Agente sugeriu mudancas?" do painel: regra calculada no DTO da revisao.</summary>
public class MongoReviewSuggestionTests
{
  private static MongoReviewRecord Review(string status = "completed", bool invoked = true, params MongoQueryReview[] queries)
    => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "RIC-282", "hr-management", "owner",
      DateTime.UtcNow, status, SpecialistInvoked: invoked, Queries: queries);

  private static MongoQueryReview Query(string changeStatus, string recommendation = "Criar indice { companyGroupId: 1 }")
    => new("employee-by-group", "Employee", "{}", "resumo", recommendation, changeStatus);

  [Theory]
  [InlineData("pending", true)]
  [InlineData("blocked", true)]
  [InlineData("completed", false)]
  [InlineData("no-impact", false)]
  public void NaoAnalisada_Nulo(string status, bool invoked)
    => Assert.Null(Review(status, invoked).HasSuggestion);

  [Fact]
  public void SemImpacto_Nao() => Assert.False(Review("no-impact").HasSuggestion);

  [Fact]
  public void TodasUnchangedOuSemTexto_Nao()
    => Assert.False(Review("completed", true, Query("unchanged"), Query("recommended", " "), Query("blocked", "")).HasSuggestion);

  [Fact]
  public void BloqueadaComRecomendacao_Sim()
    => Assert.True(Review("blocked", true, Query("unchanged"), Query("blocked")).HasSuggestion);

  [Fact]
  public void BloqueadaSemChamadaConfirmada_Nulo()
    => Assert.Null(Review("blocked", false, Query("blocked")).HasSuggestion);

  [Theory]
  [InlineData("recommended")]
  [InlineData("applied")]
  [InlineData("blocked")]
  public void AoMenosUmaRecomendacaoReal_Sim(string changeStatus)
  {
    var review = Review("completed", true, Query("unchanged"), Query(changeStatus));
    Assert.True(review.HasSuggestion);
    Assert.Equal([false, true], review.Queries!.Select(q => q.IsSuggestion));
  }

  [Fact]
  public void SerializaHasSuggestionNoDtoELeRevisaoAntigaSemProblemaNemJustificativa()
  {
    var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    var json = JsonSerializer.Serialize(Review("completed", true, Query("applied")), web);
    Assert.Contains("\"hasSuggestion\":true", json);
    Assert.Contains("\"isSuggestion\":true", json);

    var old = JsonSerializer.Serialize(Review("completed", true, Query("applied")))
      .Replace(",\"Problem\":null", string.Empty).Replace(",\"Rationale\":null", string.Empty);
    var read = JsonSerializer.Deserialize<MongoReviewRecord>(old)!;
    var query = Assert.Single(read.Queries!);
    Assert.Null(query.Problem);
    Assert.Null(query.Rationale);
    Assert.True(read.HasSuggestion);
  }
}

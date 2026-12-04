using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.SprintPanel;

namespace PeopleBudget.Orchestrator.Application.UnitTests.SprintPanel;

public class GetSprintPanelQueryHandlerTests
{
  private static readonly SprintPanelSettings Settings = SprintPanelSettings.Default("DRHOPERACAO");
  private static readonly DateTime Now = new(2026, 8, 26, 12, 0, 0, DateTimeKind.Utc);

  private static readonly GetSprintPanelQuery Query =
    new("user-1", Guid.NewGuid());

  private static JiraBoardIssue Issue(
    string key,
    string status,
    decimal points = 0,
    bool hasEstimate = false,
    string issueType = "Story",
    IReadOnlyList<JiraIssueLink>? links = null,
    DateTime? statusChangedAt = null,
    DateTime? createdAt = null) =>
    new(key, $"Resumo {key}", issueType, status, null, points, hasEstimate,
        "Ricardo", statusChangedAt, [], links ?? [], createdAt);

  private static JiraSprintSnapshot Snapshot(
    IEnumerable<JiraBoardIssue> issues, JiraSprintInfo? sprint = null, int subTasks = 0,
    string? host = null) =>
    new(sprint ?? new JiraSprintInfo(
          12, "12-Operacao", "active",
          new DateOnly(2026, 8, 24), new DateOnly(2026, 8, 28)),
        [.. issues], subTasks, issues.Count(i => !i.HasEstimate), false, host);

  [Fact]
  public void EuContaConclusaoDoUsuarioPreservandoStatusJiraEOrdenaPelaConclusao()
  {
    var older = Issue("A-1", "Teste de Aceitação Concluído") with
      { DevelopmentEvidence = new("C-1", DateTimeOffset.Parse("2026-08-20T12:00:00Z"), "Codificacao encerrada") };
    var newer = Issue("A-2", "Code Review Concluído") with
      { DevelopmentEvidence = new("C-2", DateTimeOffset.Parse("2026-08-25T12:00:00Z"), "Codificacao encerrada") };
    var cancelled = newer with { Key = "A-3", Status = "Cancelado" };
    var result = GetSprintPanelQueryHandler.Aggregate(Snapshot([older, newer, cancelled]), Settings, Query with { OnlyMine = true }, Now);
    Assert.Equal(0, result.Buckets.Single(b => b.Bucket == SprintPanelBuckets.Todo).Tally.IssueCount);
    Assert.Equal(1, result.Buckets.Single(b => b.Bucket == SprintPanelBuckets.Done).Tally.IssueCount);
    Assert.Equal(1, result.Buckets.Single(b => b.Bucket == SprintPanelBuckets.CodeReview).Tally.IssueCount);
    Assert.Equal("A-2", result.Issues[0].Key);
    Assert.Equal("Code Review Concluído", result.Issues[0].Status);
    Assert.Equal(SprintPanelBuckets.CodeReview, result.Issues[0].Bucket);
    Assert.Equal(SprintPanelBuckets.Excluded, result.Issues.Single(i => i.Key == "A-3").Bucket);
  }

  [Fact]
  public void Aggregate_EuContaKpisPelosStatusAtuaisDoBoard()
  {
    var issues = new[]
    {
      Issue("B-1", "Backlog"), Issue("B-2", "Comprometido"),
      Issue("D-1", "Em Desenvolvimento"), Issue("D-2", "Desenvolvimento Concluído"),
      Issue("R-1", "Em Code Review"), Issue("R-2", "Code Review Concluído"),
      Issue("T-1", "Em Teste de Aceitação"), Issue("T-2", "Teste de Aceitação Concluído"),
      Issue("O-1", "Fase sem mapeamento"),
    }.Select(i => i with { DevelopmentEvidence = new(i.Key + "-COD", DateTimeOffset.Parse("2026-08-20T12:00:00Z"), "Codificacao encerrada") }).ToList();
    var result = GetSprintPanelQueryHandler.Aggregate(Snapshot(issues), Settings, Query with { OnlyMine = true }, Now);
    var buckets = result.Buckets.ToDictionary(b => b.Bucket, b => b.Tally.IssueCount);
    Assert.Equal(2, buckets[SprintPanelBuckets.Todo]);
    Assert.Equal(2, buckets[SprintPanelBuckets.Development]);
    Assert.Equal(2, buckets[SprintPanelBuckets.CodeReview]);
    Assert.Equal(1, buckets[SprintPanelBuckets.Testing]);
    Assert.Equal(1, buckets[SprintPanelBuckets.Done]);
    Assert.Equal(9, result.Issues.Count);
    Assert.Equal("unmapped", result.Issues.Single(i => i.Key == "O-1").Bucket);
  }

  [Fact]
  public void Aggregate_MapeiaStatusParaBuckets()
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Backlog"),
      Issue("A-2", "Comprometido"),
      Issue("A-3", "Em Andamento"),
      Issue("A-4", "Em Desenvolvimento"),
      Issue("A-5", "Em Code Review"),
      Issue("A-6", "Concluido"),
      Issue("A-7", "Closed"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);
    var bucket = result.Buckets.ToDictionary(b => b.Bucket, b => b.Tally.IssueCount);

    Assert.Equal(2, bucket[SprintPanelBuckets.Todo]);
    Assert.Equal(2, bucket[SprintPanelBuckets.Development]);
    Assert.Equal(1, bucket[SprintPanelBuckets.CodeReview]);
    Assert.Equal(0, bucket[SprintPanelBuckets.Testing]);
    Assert.Equal(2, bucket[SprintPanelBuckets.Done]);
  }

  [Fact]
  public void Aggregate_CanceladoNaoContaComoConcluido()
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Concluido"),
      Issue("A-2", "Cancelado"),
      Issue("A-3", "Cancelado"),
      Issue("A-4", "Backlog"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);
    var done = result.Buckets.Single(b => b.Bucket == SprintPanelBuckets.Done);

    Assert.Equal(1, done.Tally.IssueCount);
    Assert.Equal(2, result.Committed.IssueCount);
  }

  [Fact]
  public void Aggregate_StatusNaoMapeadoViraAvisoENaoSomeDaContagem()
  {
    var snapshot = Snapshot([Issue("A-1", "Impedido"), Issue("A-2", "Concluido")]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Contains("Impedido", result.UnmappedStatuses);
    Assert.Equal(2, result.Committed.IssueCount);
  }

  [Fact]
  public void Aggregate_RitmoUsaContagemDeIssuesENaoPontos()
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Concluido", 9.5m, hasEstimate: true),
      Issue("A-2", "Backlog"),
      Issue("A-3", "Backlog"),
      Issue("A-4", "Backlog"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal("issues", result.Pace.Metric);
    Assert.Equal(25m, result.Pace.CompletedPercent);
    Assert.Equal(100m, result.Pace.CompletedPercentByDays);
  }

  [Fact]
  public void Aggregate_MedeTempoDecorridoEmDiasUteis()
  {
    var snapshot = Snapshot([Issue("A-1", "Concluido"), Issue("A-2", "Backlog")]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(5, result.Period.BusinessDaysTotal);
    Assert.Equal(3, result.Period.BusinessDaysElapsed);
    Assert.Equal(60m, result.Pace.ElapsedPercent);
  }

  [Theory]
  [InlineData(4, 0, "onTrack")]
  [InlineData(3, 1, "onTrack")]
  [InlineData(2, 2, "attention")]
  [InlineData(1, 3, "late")]
  public void Aggregate_ClassificaSaudePeloDelta(int done, int todo, string expected)
  {
    var issues = Enumerable.Range(0, done).Select(i => Issue($"D-{i}", "Concluido"))
      .Concat(Enumerable.Range(0, todo).Select(i => Issue($"T-{i}", "Backlog")));

    var result = GetSprintPanelQueryHandler.Aggregate(Snapshot(issues), Settings, Query, Now);

    Assert.Equal(expected, result.Pace.Health);
  }

  [Fact]
  public void Aggregate_ContaIssuesSemEstimativaParaAvisoDeCobertura()
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Concluido", 5m, hasEstimate: true),
      Issue("A-2", "Backlog"),
      Issue("A-3", "Backlog"),
    ], subTasks: 39);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(3, result.Coverage.IssuesTotal);
    Assert.Equal(2, result.Coverage.IssuesWithoutEstimate);
    Assert.Equal(33.3m, result.Coverage.EstimatedPercent);
    Assert.Equal(39, result.Coverage.SubTasksExcluded);
  }

  [Fact]
  public void Aggregate_DetectaRetrabalhoPeloTipoMesmoSemVinculo()
  {
    var snapshot = Snapshot(
    [
      Issue("M-1", "Em Code Review", issueType: "Manutencao"),
      Issue("M-2", "Concluido", issueType: "Manutencao",
        links: [new JiraIssueLink("Cloners", "outward", "A-710")]),
      Issue("A-1", "Backlog"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(2, result.Rework.Count);
    Assert.Equal(2, result.ReworkTally.IssueCount);
    Assert.Null(result.Rework[0].OriginKey);
    Assert.Equal("A-710", result.Rework[1].OriginKey);
    Assert.Equal("Cloners", result.Rework[1].OriginLinkType);
  }

  [Fact]
  public void Aggregate_PessoalNaoContaManutencaoSoPorqueFoiCorrigidaPorMim()
  {
    var snapshot = Snapshot([Issue("M-1", "Concluido", issueType: "Manutencao",
      links: [new JiraIssueLink("Cloners", "outward", "A-1")])]);
    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query with { OnlyMine = true }, Now);
    Assert.Empty(result.Rework);
    Assert.Equal(0, result.ReworkTally.IssueCount);
    Assert.Equal(1, result.Committed.IssueCount);
  }

  [Fact]
  public void Aggregate_RetrabalhoPessoalIndependeDeQuemCorrigeESemDuplicarEntregas()
  {
    var evidence = new JiraReworkEvidence(Issue("M-1", "Backlog", 3, issueType: "Manutencao"),
      "A-1", "Causado por", "QA", DateTimeOffset.Parse("2026-08-26T12:00:00Z"));
    var cancelled = evidence with { Maintenance = Issue("M-2", "Cancelado", 5, issueType: "Manutencao") };
    var snapshot = Snapshot([Issue("A-1", "Concluido", 2)], host: "https://jira.example") with
      { VerifiedRework = [evidence, evidence, cancelled] };
    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query with { OnlyMine = true }, Now);
    Assert.Single(result.Rework);
    Assert.Equal(3, result.ReworkTally.EstimatedDays);
    Assert.Equal(1, result.ReworkTally.IssueCount);
    Assert.Equal(1, result.Committed.IssueCount);
    Assert.Equal("https://jira.example/browse/A-1", result.Rework[0].OriginUrl);
    Assert.Equal("QA", result.Rework[0].QaName);
  }

  [Fact]
  public void Aggregate_SomaPontosIgnorandoIssueSemEstimativa()
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Concluido", 9.5m, hasEstimate: true),
      Issue("A-2", "Em Andamento", 4m, hasEstimate: true),
      Issue("A-3", "Backlog"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(13.5m, result.Committed.EstimatedDays);
    Assert.Equal(3, result.Committed.IssueCount);
  }

  [Fact]
  public void Aggregate_SprintSemDatasNaoQuebraOGauge()
  {
    var snapshot = Snapshot(
      [Issue("A-1", "Concluido")],
      new JiraSprintInfo(null, "Sem datas", "active", null, null));

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(0, result.Period.BusinessDaysTotal);
    Assert.Equal(0m, result.Pace.ElapsedPercent);
    Assert.Equal(100m, result.Pace.CompletedPercent);
  }

  [Fact]
  public void Aggregate_EmAndamentoSomaDesenvolvimentoCodeReviewETeste()
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Em Andamento", 2m, hasEstimate: true),
      Issue("A-2", "Em Code Review", 1m, hasEstimate: true),
      Issue("A-3", "Em Teste de Aceitacao", 3m, hasEstimate: true),
      Issue("A-4", "Backlog"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(3, result.InProgress.IssueCount);
    Assert.Equal(6m, result.InProgress.EstimatedDays);
  }

  [Fact]
  public void Aggregate_ListaRetrabalhoCanceladoSemSomarNoTotal()
  {
    var snapshot = Snapshot(
    [
      Issue("M-1", "Em Code Review", 3m, hasEstimate: true, issueType: "Manutencao"),
      Issue("M-2", "Cancelado", 5m, hasEstimate: true, issueType: "Manutencao"),
      Issue("A-1", "Cancelado", 8m, hasEstimate: true),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(2, result.Rework.Count);
    Assert.Equal("M-1", result.Rework[0].Key);
    Assert.Equal("M-2", result.Rework[1].Key);
    Assert.Equal(SprintPanelBuckets.Excluded, result.Rework[1].Bucket);
    Assert.Equal(1, result.ReworkTally.IssueCount);
    Assert.Equal(3m, result.ReworkTally.EstimatedDays);
    Assert.Equal(1, result.Committed.IssueCount);
  }

  [Fact]
  public void Aggregate_ListaTodasAsIssuesDaSprintComLinkEOrdenadasPorBucket()
  {
    var snapshot = Snapshot(
    [
      Issue("A-3", "Concluido", 2m, hasEstimate: true),
      Issue("A-1", "Backlog"),
      Issue("A-4", "Cancelado"),
      Issue("A-2", "Em Andamento", 5m, hasEstimate: true, issueType: "Manutencao"),
    ],
    host: "https://jira.exemplo.com/");

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Equal(4, result.Issues.Count);
    Assert.Equal(["A-1", "A-2", "A-3", "A-4"], result.Issues.Select(i => i.Key));
    Assert.Equal(SprintPanelBuckets.Excluded, result.Issues[3].Bucket);
    Assert.Equal("https://jira.exemplo.com/browse/A-1", result.Issues[0].Url);
    Assert.Equal("Ricardo", result.Issues[0].AssigneeName);
    Assert.Equal(5m, result.Issues[1].EstimatedDays);
  }

  [Fact]
  public void Aggregate_IssueSemHostSaiSemLink()
  {
    var snapshot = Snapshot([Issue("A-1", "Backlog")]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);

    Assert.Null(Assert.Single(result.Issues).Url);
  }

  [Fact]
  public void Aggregate_MarcaComoNaoPlanejadaAIssueCriadaDepoisDoInicioDaSprint()
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Backlog", createdAt: new DateTime(2026, 8, 22, 10, 0, 0, DateTimeKind.Utc)),
      Issue("A-2", "Backlog", createdAt: new DateTime(2026, 8, 26, 10, 0, 0, DateTimeKind.Utc)),
      Issue("A-3", "Backlog", createdAt: new DateTime(2026, 8, 24, 23, 0, 0, DateTimeKind.Utc)),
      Issue("A-4", "Backlog"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query, Now);
    var byKey = result.Issues.ToDictionary(i => i.Key);

    Assert.False(byKey["A-1"].AddedAfterSprintStart);
    Assert.True(byKey["A-2"].AddedAfterSprintStart);
    Assert.False(byKey["A-3"].AddedAfterSprintStart);
    Assert.Null(byKey["A-4"].AddedAfterSprintStart);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Aggregate_LevaODesenvolvedorDaIssueParaATabela(bool onlyMine)
  {
    var snapshot = Snapshot(
    [
      Issue("A-1", "Concluído") with { DeveloperName = "Pedro Rafael da Cruz Almeida" },
      Issue("A-2", "Concluído"),
    ]);

    var result = GetSprintPanelQueryHandler.Aggregate(snapshot, Settings, Query with { OnlyMine = onlyMine }, Now);
    var byKey = result.Issues.ToDictionary(i => i.Key);

    Assert.Equal("Pedro Rafael da Cruz Almeida", byKey["A-1"].DeveloperName);
    Assert.Equal("Ricardo", byKey["A-1"].AssigneeName);
    Assert.Null(byKey["A-2"].DeveloperName);
  }
}

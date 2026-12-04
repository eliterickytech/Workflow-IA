using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Commands.Configuration;
using PeopleBudget.Orchestrator.Application.Queries.Estimation;
using PeopleBudget.Orchestrator.Application.Queries.Roi;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Configuration;

// Cobre EstimationRuleHandlers e RoiSettingsHandlers: leitura com default/fallback,
// validacoes de entrada e normalizacao (unit lowercase, chaves de dicionario).
// Pos-M089/M090 as settings deixaram de ter repo proprio e vivem em
// project_settings, acessadas via IProjectSettingsRepository (por projeto).
public class ConfigurationHandlersTests
{
  private readonly IProjectSettingsRepository _repository = Substitute.For<IProjectSettingsRepository>();
  private readonly Guid _projectId = Guid.NewGuid();

  private RoiSettingsHandlers NewRoiHandler(RoiOptions? fallback = null)
    => new(_repository, Options.Create(fallback ?? new RoiOptions()));

  // ==== EstimationRuleHandlers ====

  [Fact]
  public async Task GetEstimationRule_WhenRepoEmpty_ReturnsDefaults()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = new EstimationRuleHandlers(_repository);

    var dto = await handler.Handle(new GetEstimationRuleQuery(_projectId), CancellationToken.None);

    // Sem documento no projeto: default do POCO (days, 8h/ponto, 1d/ponto, sem autor).
    Assert.Equal("days", dto.Unit);
    Assert.Equal(8m, dto.HoursPerPoint);
    Assert.Equal(1m, dto.DaysPerPoint);
    Assert.Null(dto.UpdatedBy);
  }

  [Fact]
  public async Task GetEstimationRule_WhenStored_MapsStored()
  {
    var stored = new EstimationRule { Unit = "hours", HoursPerPoint = 6m, DaysPerPoint = 2m };
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>())
      .Returns(new ProjectSettings { Rule = new RuleSettings { Estimation = stored } });
    var handler = new EstimationRuleHandlers(_repository);

    var dto = await handler.Handle(new GetEstimationRuleQuery(_projectId), CancellationToken.None);

    Assert.Equal("hours", dto.Unit);
    Assert.Equal(6m, dto.HoursPerPoint);
    Assert.Equal(2m, dto.DaysPerPoint);
  }

  [Fact]
  public async Task UpdateEstimationRule_WithAllValidValues_NormalizesAndUpserts()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = new EstimationRuleHandlers(_repository);
    var actor = Guid.NewGuid();
    var req = new UpdateEstimationRuleRequest("Hours", 5m, 3m);

    var dto = await handler.Handle(
      new UpdateEstimationRuleCommand(req, actor, _projectId), CancellationToken.None);

    // Unit normalizado para minusculas; horas/dias por ponto aplicados; autor gravado.
    Assert.Equal("hours", dto.Unit);
    Assert.Equal(5m, dto.HoursPerPoint);
    Assert.Equal(3m, dto.DaysPerPoint);
    Assert.Equal(actor.ToString(), dto.UpdatedBy);
    await _repository.Received(1).UpsertEstimationAsync(
      _projectId, Arg.Any<EstimationRule>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateEstimationRule_WithNoFields_KeepsDefaultsButSetsAuthor()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = new EstimationRuleHandlers(_repository);
    var actor = Guid.NewGuid();

    // Unit em branco, horas/dias nulos: nenhum ramo de atribuicao roda.
    var dto = await handler.Handle(
      new UpdateEstimationRuleCommand(new UpdateEstimationRuleRequest(), actor, _projectId),
      CancellationToken.None);

    Assert.Equal("days", dto.Unit);
    Assert.Equal(actor.ToString(), dto.UpdatedBy);
    await _repository.Received(1).UpsertEstimationAsync(
      _projectId, Arg.Any<EstimationRule>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateEstimationRule_WithInvalidUnit_Throws()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = new EstimationRuleHandlers(_repository);

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(
        new UpdateEstimationRuleCommand(new UpdateEstimationRuleRequest("weeks"), Guid.NewGuid(), _projectId),
        CancellationToken.None));
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-1)]
  public async Task UpdateEstimationRule_WithNonPositiveHoursPerPoint_Throws(int hours)
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = new EstimationRuleHandlers(_repository);
    var req = new UpdateEstimationRuleRequest(HoursPerPoint: hours);

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(
        new UpdateEstimationRuleCommand(req, Guid.NewGuid(), _projectId), CancellationToken.None));
  }

  [Fact]
  public async Task UpdateEstimationRule_WithNonPositiveDaysPerPoint_Throws()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = new EstimationRuleHandlers(_repository);
    var req = new UpdateEstimationRuleRequest(DaysPerPoint: 0m);

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(
        new UpdateEstimationRuleCommand(req, Guid.NewGuid(), _projectId), CancellationToken.None));
  }

  // ==== RoiSettingsHandlers ====

  [Fact]
  public async Task GetRoiSettings_WhenRepoEmpty_UsesAppsettingsFallback()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = NewRoiHandler();

    var dto = await handler.Handle(new GetRoiSettingsQuery(_projectId), CancellationToken.None);

    // Fallback = defaults do RoiOptions (50 USD/h + baseline por workflow).
    Assert.Equal(50m, dto.HourlyRateUsd);
    Assert.Equal(4m, dto.ManualHoursPerWorkflow["basic"]);
    Assert.Equal(16m, dto.ManualHoursPerWorkflow["middle"]);
  }

  [Fact]
  public async Task GetRoiSettings_WhenStored_MapsStored()
  {
    var stored = new RoiSettings
    {
      HourlyRateUsd = 120m,
      ManualHoursPerWorkflow = new Dictionary<string, decimal> { ["basic"] = 2m }
    };
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>())
      .Returns(new ProjectSettings { Roi = stored });
    var handler = NewRoiHandler();

    var dto = await handler.Handle(new GetRoiSettingsQuery(_projectId), CancellationToken.None);

    Assert.Equal(120m, dto.HourlyRateUsd);
    Assert.Equal(2m, dto.ManualHoursPerWorkflow["basic"]);
  }

  [Fact]
  public async Task UpdateRoiSettings_WithValidRateAndMap_LowercasesKeysAndUpserts()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = NewRoiHandler();
    var actor = Guid.NewGuid();
    var req = new UpdateRoiSettingsRequest(
      HourlyRateUsd: 75m,
      ManualHoursPerWorkflow: new Dictionary<string, decimal> { ["BASIC"] = 3m, ["Middle"] = 9m });

    var dto = await handler.Handle(
      new UpdateRoiSettingsCommand(req, actor, _projectId), CancellationToken.None);

    Assert.Equal(75m, dto.HourlyRateUsd);
    // Chaves normalizadas para minusculas.
    Assert.Equal(3m, dto.ManualHoursPerWorkflow["basic"]);
    Assert.Equal(9m, dto.ManualHoursPerWorkflow["middle"]);
    Assert.Equal(actor.ToString(), dto.UpdatedBy);
    await _repository.Received(1).UpsertRoiAsync(
      _projectId, Arg.Any<RoiSettings>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateRoiSettings_WithNoFields_KeepsFallbackButSetsAuthor()
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = NewRoiHandler();
    var actor = Guid.NewGuid();

    // HourlyRate nulo e mapa nulo: nenhum ramo de atribuicao roda.
    var dto = await handler.Handle(
      new UpdateRoiSettingsCommand(new UpdateRoiSettingsRequest(null, null), actor, _projectId),
      CancellationToken.None);

    Assert.Equal(50m, dto.HourlyRateUsd);
    Assert.Equal(actor.ToString(), dto.UpdatedBy);
    await _repository.Received(1).UpsertRoiAsync(
      _projectId, Arg.Any<RoiSettings>(), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-5)]
  public async Task UpdateRoiSettings_WithNonPositiveRate_Throws(int rate)
  {
    _repository.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);
    var handler = NewRoiHandler();
    var req = new UpdateRoiSettingsRequest(HourlyRateUsd: rate, ManualHoursPerWorkflow: null);

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(
        new UpdateRoiSettingsCommand(req, Guid.NewGuid(), _projectId), CancellationToken.None));
  }
}

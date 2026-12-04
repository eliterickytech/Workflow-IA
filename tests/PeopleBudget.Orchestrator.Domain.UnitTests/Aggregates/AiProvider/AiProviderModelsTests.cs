using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.AiProvider;

/// <summary>
/// RIC-215: os modelos passam a viver no catalogo do provider, com habilitar e
/// desabilitar. A regra que sustenta a execucao e "havendo modelo habilitado,
/// EXATAMENTE um e o padrao" — sem ela a resolucao do modelo em runtime nao tem
/// resposta, que e o buraco que os hardcodes tapavam.
/// </summary>
public class AiProviderModelsTests
{
  private static Orchestrator.Domain.Aggregates.AiProvider.AiProvider NewProvider()
    => Orchestrator.Domain.Aggregates.AiProvider.AiProvider.Create("anthropic", null, isDefault: true);

  [Fact]
  public void FirstEnabledModel_BecomesDefaultOnItsOwn()
  {
    var provider = NewProvider();

    var model = provider.AddModel("claude-opus-4-8");

    Assert.True(model.IsDefault);
    Assert.Equal(model.Id, provider.DefaultModel!.Id);
  }

  [Fact]
  public void AddingMoreModels_DoesNotStealTheDefault()
  {
    var provider = NewProvider();
    var first = provider.AddModel("claude-opus-4-8");
    provider.AddModel("claude-sonnet-4-5");

    Assert.Equal(first.Id, provider.DefaultModel!.Id);
    Assert.Single(provider.Models, m => m.IsDefault);
  }

  [Fact]
  public void SetDefaultModel_MovesTheFlagAndKeepsExactlyOne()
  {
    var provider = NewProvider();
    provider.AddModel("claude-opus-4-8");
    var sonnet = provider.AddModel("claude-sonnet-4-5");

    provider.SetDefaultModel(sonnet.Id);

    Assert.Equal(sonnet.Id, provider.DefaultModel!.Id);
    Assert.Single(provider.Models, m => m.IsDefault);
  }

  /// <summary>Eleger um modelo desabilitado seria eleger justamente o que ninguem
  /// pode usar.</summary>
  [Fact]
  public void DisabledModel_CannotBecomeDefault()
  {
    var provider = NewProvider();
    provider.AddModel("claude-opus-4-8");
    var haiku = provider.AddModel("claude-haiku-4-5", isEnabled: false);

    var ex = Assert.Throws<DomainException>(() => provider.SetDefaultModel(haiku.Id));
    Assert.Contains("desabilitado", ex.Message);
  }

  /// <summary>Desabilitar o padrao e permitido quando ha quem assuma — e o sucessor
  /// e promovido na hora, para o provider nunca ficar sem padrao.</summary>
  [Fact]
  public void DisablingTheDefault_PromotesAnotherEnabledModel()
  {
    var provider = NewProvider();
    var opus = provider.AddModel("claude-opus-4-8");
    var sonnet = provider.AddModel("claude-sonnet-4-5");

    provider.SetModelEnabled(opus.Id, false);

    Assert.False(opus.IsDefault);
    Assert.Equal(sonnet.Id, provider.DefaultModel!.Id);
  }

  /// <summary>Sem sucessor, desabilitar o unico habilitado deixaria o provider sem
  /// nenhum modelo utilizavel — a execucao quebraria ao resolver o modelo.</summary>
  [Fact]
  public void DisablingTheOnlyEnabledModel_IsRejected()
  {
    var provider = NewProvider();
    var opus = provider.AddModel("claude-opus-4-8");

    var ex = Assert.Throws<DomainException>(() => provider.SetModelEnabled(opus.Id, false));
    Assert.Contains("unico modelo habilitado", ex.Message);
    Assert.True(provider.DefaultModel is not null);
  }

  [Fact]
  public void RemovingTheDefault_PromotesAnotherEnabledModel()
  {
    var provider = NewProvider();
    var opus = provider.AddModel("claude-opus-4-8");
    var sonnet = provider.AddModel("claude-sonnet-4-5");

    provider.RemoveModel(opus.Id);

    Assert.Equal(sonnet.Id, provider.DefaultModel!.Id);
  }

  [Fact]
  public void ProviderWithoutEnabledModels_HasNoDefault()
  {
    var provider = NewProvider();
    var opus = provider.AddModel("claude-opus-4-8");
    provider.RemoveModel(opus.Id);

    Assert.Null(provider.DefaultModel);
    Assert.Empty(provider.Models);
  }

  [Fact]
  public void DuplicateModelName_IsRejected()
  {
    var provider = NewProvider();
    provider.AddModel("claude-opus-4-8");

    var ex = Assert.Throws<DomainException>(() => provider.AddModel("CLAUDE-OPUS-4-8"));
    Assert.Contains("ja tem um modelo", ex.Message);
  }

  [Fact]
  public void ModelAddedDisabled_DoesNotBecomeDefault()
  {
    var provider = NewProvider();

    var haiku = provider.AddModel("claude-haiku-4-5", isEnabled: false);

    Assert.False(haiku.IsDefault);
    Assert.Null(provider.DefaultModel);
  }
}

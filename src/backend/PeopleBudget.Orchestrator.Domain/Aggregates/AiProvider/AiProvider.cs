using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;

public class AiProvider : AggregateRoot<AiProviderId>, IProjectScoped
{
  private List<AiModel> _models = new();

  public string Name { get; private set; } = default!;
  /// <summary>Nome de exibicao (ex.: "OpenAI"). Cai no Name se ausente.</summary>
  public string? DisplayName { get; private set; }
  /// <summary>Icone do tile na UI (classe Font Awesome, ex.: "fa-solid fa-robot").</summary>
  public string? Icon { get; private set; }
  /// <summary>Cor do icone/tile na UI (ex.: "#10a37f").</summary>
  public string? Color { get; private set; }
  public string? BaseUrl { get; private set; }
  public bool IsDefault { get; private set; }
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado (visivel a todos).</summary>
  public Guid? ProjectId { get; private set; }
  public IReadOnlyCollection<AiModel> Models => _models.AsReadOnly();

  private AiProvider() { }

  public static AiProvider Create(
    string name,
    string? baseUrl,
    bool isDefault)
  {
    return new AiProvider
    {
      Id = AiProviderId.CreateNew(),
      Name = name.Trim(),
      BaseUrl = baseUrl,
      IsDefault = isDefault,
      IsActive = true
    };
  }

  /// <summary>Define/limpa o projeto dono (RIC-87). Null = compartilhado. O aggregate
  /// nao possui campos de auditoria (UpdatedBy/UpdatedAt), entao apenas ProjectId e
  /// alterado; o parametro mantem a assinatura uniforme dos demais catalogos.</summary>
  public void AssignProject(Guid? projectId, Guid updatedBy)
  {
    ProjectId = projectId;
  }

  /// <summary>Modelo que vale quando ninguem escolhe explicitamente: o padrao, desde
  /// que habilitado. E o que a execucao usa — por isso a invariante de existir
  /// exatamente um enquanto houver modelo habilitado.</summary>
  public AiModel? DefaultModel => _models.FirstOrDefault(model => model.IsDefault && model.IsEnabled);

  /// <summary>Acrescenta um modelo ao catalogo do provider. O primeiro modelo
  /// habilitado vira o padrao sozinho — provider com modelo mas sem padrao seria um
  /// estado que a execucao nao sabe resolver.</summary>
  public AiModel AddModel(
    string name,
    string? displayName = null,
    IEnumerable<string>? capabilities = null,
    int? maxTokens = null,
    decimal? inputCostPer1MUsd = null,
    decimal? outputCostPer1MUsd = null,
    bool isEnabled = true)
  {
    if (string.IsNullOrWhiteSpace(name))
      throw new DomainException("Nome do modelo e obrigatorio.");

    var normalized = name.Trim();
    if (_models.Any(model => string.Equals(model.Name, normalized, StringComparison.OrdinalIgnoreCase)))
      throw new DomainException($"O provider '{Name}' ja tem um modelo chamado '{normalized}'.");

    var model = new AiModel(
      AiModelId.CreateNew(),
      Id,
      normalized,
      string.IsNullOrWhiteSpace(displayName) ? normalized : displayName.Trim(),
      capabilities,
      maxTokens,
      isDefault: false,
      inputCostPer1MUsd,
      outputCostPer1MUsd,
      isEnabled);

    _models.Add(model);
    EnsureSingleDefault();
    return model;
  }

  /// <summary>Elege o padrao. Modelo desabilitado nao pode ser padrao: seria eleger
  /// justamente o que ninguem pode usar.</summary>
  public void SetDefaultModel(AiModelId modelId)
  {
    var target = _models.FirstOrDefault(model => model.Id == modelId)
      ?? throw new DomainException("Modelo nao encontrado neste provider.");

    if (!target.IsEnabled)
      throw new DomainException($"O modelo '{target.Name}' esta desabilitado e nao pode ser o padrao.");

    foreach (var model in _models)
      model.SetDefault(model.Id == modelId);
  }

  /// <summary>Habilita/desabilita um modelo. Desabilitar o padrao so e permitido se
  /// houver outro habilitado para assumir — senao o provider ficaria sem modelo
  /// utilizavel e a execucao quebraria na hora de resolver.</summary>
  public void SetModelEnabled(AiModelId modelId, bool isEnabled)
  {
    var target = _models.FirstOrDefault(model => model.Id == modelId)
      ?? throw new DomainException("Modelo nao encontrado neste provider.");

    if (!isEnabled && target.IsDefault && !_models.Any(m => m.Id != modelId && m.IsEnabled))
      throw new DomainException(
        $"'{target.Name}' e o unico modelo habilitado do provider '{Name}': habilite outro antes de desabilita-lo.");

    target.SetEnabled(isEnabled);
    if (!isEnabled) target.SetDefault(false);
    EnsureSingleDefault();
  }

  public void RemoveModel(AiModelId modelId)
  {
    var target = _models.FirstOrDefault(model => model.Id == modelId)
      ?? throw new DomainException("Modelo nao encontrado neste provider.");

    _models.Remove(target);
    EnsureSingleDefault();
  }

  /// <summary>
  /// Garante a invariante central (RIC-215): havendo modelo habilitado, EXATAMENTE um
  /// deles e o padrao. Promove o primeiro habilitado quando o padrao sumiu (removido,
  /// desabilitado, ou documento legado que nunca teve padrao) e derruba duplicidade —
  /// o banco tem seeds antigos e nada impedia dois `isDefault: true`.
  /// </summary>
  private void EnsureSingleDefault()
  {
    var enabled = _models.Where(model => model.IsEnabled).ToList();
    if (enabled.Count == 0)
    {
      foreach (var model in _models) model.SetDefault(false);
      return;
    }

    var current = enabled.Where(model => model.IsDefault).ToList();
    var elected = current.FirstOrDefault() ?? enabled[0];

    foreach (var model in _models)
      model.SetDefault(model.Id == elected.Id);
  }
}

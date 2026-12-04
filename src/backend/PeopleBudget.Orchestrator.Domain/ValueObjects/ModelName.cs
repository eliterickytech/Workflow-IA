using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

public record ModelName
{
  /// <summary>Modelos com validacao explicita. NAO eh exaustivo — modelos
  /// novos sao aceitos por prefixo abaixo.</summary>
  private static readonly HashSet<string> KnownModels = new(StringComparer.OrdinalIgnoreCase)
  {
    "gpt-4o", "gpt-4o-mini", "gpt-4-turbo", "o1", "o1-mini", "o3-mini",
    "gpt-5", "gpt-5.3", "gpt-5.3-codex",
    "claude-sonnet-4", "claude-sonnet-4-6", "claude-opus-4", "claude-opus-4-7", "claude-opus-4-8",
    "claude-haiku-4-5", "claude-fable-5"
  };

  private static readonly string[] AllowedPrefixes = new[]
  {
    "gpt-", "o1", "o3", "claude-"
  };

  public string Value { get; }

  public ModelName(string value)
  {
    if (string.IsNullOrWhiteSpace(value))
      throw new DomainException("ModelName cannot be empty.");
    if (!KnownModels.Contains(value) &&
        !AllowedPrefixes.Any(p => value.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
      throw new DomainException($"ModelName '{value}' nao tem prefixo conhecido (gpt-/o1/o3/claude-).");
    Value = value;
  }
}

using System.Collections.Generic;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Project;

/// <summary>
/// Substituicao pura dos placeholders de MATERIALIZACAO do template de satelite (RIC-109):
/// <c>{{SLUG}}</c>, <c>{{REPO}}</c>, <c>{{STACK_DIR}}</c>. O placeholder de RUNTIME
/// <c>{ISSUE}</c> (chaves simples) NUNCA e substituido — o agente resolve por atividade.
///
/// Sem IO, sem banco: dado o conteudo do template + o contexto de um satelite, devolve o
/// conteudo materializado. A escrita fisica e o diff/dry-run ficam na Infrastructure.
/// </summary>
public static class SatelliteTemplateRenderer
{
  public const string SlugPlaceholder = "{{SLUG}}";
  public const string RepoPlaceholder = "{{REPO}}";
  public const string StackDirPlaceholder = "{{STACK_DIR}}";

  /// <summary>
  /// Materializa o template para um satelite. So os placeholders duplos sao trocados;
  /// <c>{ISSUE}</c> permanece literal.
  /// </summary>
  public static string Render(string templateContent, string slug, string repo, string stackDir)
  {
    if (templateContent is null) return string.Empty;
    return templateContent
      .Replace(SlugPlaceholder, slug ?? string.Empty)
      .Replace(RepoPlaceholder, repo ?? string.Empty)
      .Replace(StackDirPlaceholder, stackDir ?? string.Empty);
  }

  /// <summary>
  /// Placeholders de materializacao ainda presentes num texto (deveria ser vazio apos
  /// <see cref="Render"/> com contexto completo). Util para o dry-run acusar mapeamento faltando.
  /// <c>{ISSUE}</c> nao conta — e de runtime.
  /// </summary>
  public static IReadOnlyList<string> UnresolvedPlaceholders(string content)
  {
    var pending = new List<string>();
    if (content is null) return pending;
    foreach (var placeholder in new[] { SlugPlaceholder, RepoPlaceholder, StackDirPlaceholder })
      if (content.Contains(placeholder, System.StringComparison.Ordinal))
        pending.Add(placeholder);
    return pending;
  }
}

namespace PeopleBudget.Orchestrator.Shared.Git;

/// <summary>
/// PONTO UNICO do nome da branch de trabalho no ecossistema PeopleBudget: e exatamente o
/// codigo da ISSUE, sem prefixo (<c>feature/</c>, <c>operacoes/</c>) e sem sufixo
/// (<c>-dev</c>).
///
/// <para>Existe porque a mesma regra vivia em quatro lugares, dois deles se contradizendo
/// (RIC-227, Frente 10). O resolvedor de workspace montava <c>{squad}/{ISSUE}</c> — com o
/// squad vindo do PRIMEIRO projeto do PRIMEIRO squad do usuario, ou seja, dependente da
/// ordem no documento; a skill registrada no banco descrevia <c>{ISSUE}-dev</c>; a skill em
/// arquivo e o guard dos hooks diziam <c>{ISSUE}</c>. O sistema chegou ao ponto de BLOQUEAR,
/// pelo proprio guardrail, o nome que ele mesmo havia gerado e injetado no prompt.</para>
///
/// <para>Mora em Contracts porque o executavel de hooks e Native AOT e referencia somente
/// este assembly — qualquer outro lugar criaria a quinta copia.</para>
/// </summary>
public static class WorkingBranchName
{
  /// <summary>Separador do rotulo de atividade no formato <c>{codigo} - {titulo}</c>.</summary>
  private const string LabelSeparator = " - ";

  /// <summary>Usado quando nao ha rotulo utilizavel: nome valido e obviamente generico, para
  /// nao criar branch com nome vazio nem mascarar o problema com algo plausivel.</summary>
  public const string Fallback = "EXECUTION";

  /// <summary>
  /// Extrai a chave da ISSUE do rotulo da atividade. UNICA extracao do sistema: antes havia
  /// duas copias do mesmo <c>Split(" - ")</c>, que podiam divergir sem ninguem notar.
  /// </summary>
  /// <param name="activityLabel">Rotulo no formato <c>{codigo} - {titulo}</c>.</param>
  public static string IssueKeyOf(string? activityLabel)
  {
    if (string.IsNullOrWhiteSpace(activityLabel))
      return string.Empty;

    var separatorAt = activityLabel.IndexOf(LabelSeparator, StringComparison.Ordinal);
    var key = separatorAt >= 0 ? activityLabel[..separatorAt] : activityLabel;

    return key.Trim();
  }

  /// <summary>Titulo da ISSUE no rotulo da atividade: o que vem depois do separador; vazio
  /// quando o rotulo so tem o codigo. Par de <see cref="IssueKeyOf"/>, pela mesma regra.</summary>
  /// <param name="activityLabel">Rotulo no formato <c>{codigo} - {titulo}</c>.</param>
  public static string IssueTitleOf(string? activityLabel)
  {
    if (string.IsNullOrWhiteSpace(activityLabel))
      return string.Empty;

    var separatorAt = activityLabel.IndexOf(LabelSeparator, StringComparison.Ordinal);
    return separatorAt >= 0 ? activityLabel[(separatorAt + LabelSeparator.Length)..].Trim() : string.Empty;
  }

  /// <summary>
  /// Nome da branch para uma atividade. Sanitiza para caracteres validos em ref do git,
  /// preservando o codigo em maiusculas como no tracker.
  /// </summary>
  /// <param name="activityLabel">Rotulo no formato <c>{codigo} - {titulo}</c>.</param>
  public static string For(string? activityLabel)
    => Sanitize(IssueKeyOf(activityLabel));

  /// <summary>Diz se uma branch bate com a ISSUE ativa. Usado pelo guard dos hooks — a
  /// mesma regra que gera o nome tambem o valida.</summary>
  public static bool Matches(string? branch, string? issue)
  {
    if (string.IsNullOrWhiteSpace(branch) || string.IsNullOrWhiteSpace(issue))
      return false;

    return string.Equals(branch.Trim(), Sanitize(issue), StringComparison.Ordinal);
  }

  private static string Sanitize(string value)
  {
    if (string.IsNullOrWhiteSpace(value))
      return Fallback;

    var sanitized = new string(value
      .Trim()
      .ToUpperInvariant()
      .Select(character => char.IsLetterOrDigit(character) || character == '-' || character == '_'
        ? character
        : '-')
      .ToArray())
      .Trim('-');

    return string.IsNullOrWhiteSpace(sanitized) ? Fallback : sanitized;
  }
}

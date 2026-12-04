using System.Globalization;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>PR exigido e verificado pelo gate, como o comentario no tracker precisa citar.</summary>
/// <param name="Repo">Repositorio.</param>
/// <param name="Id">Numero do PR.</param>
/// <param name="Url">Endereco do PR, quando a API informa.</param>
/// <param name="CreatedAt">Abertura do PR, quando a API informa.</param>
public sealed record DeliveredPullRequest(string Repo, int Id, string? Url, DateTimeOffset? CreatedAt)
{
  /// <summary>Como o PR aparece na instrucao: a URL, ou repositorio e numero quando ela falta.</summary>
  public string Label => Url ?? $"{Repo} PR #{Id.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>Comentario da ISSUE reduzido ao que a regra le.</summary>
/// <param name="Id">Id do comentario.</param>
/// <param name="At">Ultima escrita (edicao ou, sem edicao, criacao).</param>
/// <param name="Body">Texto.</param>
public sealed record IssueComment(string Id, DateTimeOffset? At, string Body);

/// <summary>Resultado da regra.</summary>
/// <param name="Ok">Ha comentario que cumpre o criterio.</param>
/// <param name="CommentId">Comentario que cumpre, ou o mais proximo de cumprir.</param>
/// <param name="Missing">PRs que o comentario mais proximo nao cita (todos, sem candidato).</param>
/// <param name="SummaryChars">Caracteres de resumo do comentario mais proximo, sem as URLs.</param>
/// <param name="Since">Instante a partir do qual o comentario vale; null sem data de referencia.</param>
public sealed record TrackerCommentCheck(
  bool Ok, string? CommentId, IReadOnlyList<DeliveredPullRequest> Missing, int SummaryChars, DateTimeOffset? Since);

/// <summary>
/// Regra do comentario de entrega no tracker (PURA). Depois do PR verificado, a ISSUE precisa de UM
/// comentario que:
/// <list type="number">
/// <item>foi escrito (criado ou editado) depois da abertura do ultimo PR exigido; quando a data de
/// algum PR nao chega, vale o inicio da execucao como referencia minima;</item>
/// <item>cita cada PR exigido: a URL devolvida pela API ou, por robustez a variacoes de host
/// (dev.azure.com e visualstudio.com), o trecho <c>pullrequest/{id}</c>;</item>
/// <item>tem resumo de pelo menos <see cref="MinSummaryChars"/> caracteres alem das URLs (espacos
/// seguidos contam como um), para nao valer um comentario so com links.</item>
/// </list>
/// </summary>
public static partial class TrackerCommentRule
{
  /// <summary>Resumo minimo do comentario, sem contar as URLs.</summary>
  public const int MinSummaryChars = 200;

  [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase)]
  private static partial Regex UrlRegex();

  [GeneratedRegex(@"\s+")]
  private static partial Regex SpacesRegex();

  /// <summary>Avalia os comentarios da ISSUE contra os PRs exigidos.</summary>
  /// <param name="pullRequests">PRs verificados.</param>
  /// <param name="comments">Comentarios da ISSUE.</param>
  /// <param name="executionStartedAt">Inicio da execucao, referencia quando falta a data do PR.</param>
  public static TrackerCommentCheck Evaluate(
    IReadOnlyList<DeliveredPullRequest> pullRequests, IReadOnlyList<IssueComment> comments, DateTimeOffset? executionStartedAt)
  {
    var since = Since(pullRequests, executionStartedAt);
    TrackerCommentCheck? best = null;
    foreach (var comment in comments)
    {
      if (since is not null && (comment.At is null || comment.At < since)) continue;
      var missing = pullRequests.Where(pr => !Cites(comment.Body, pr)).ToList();
      var chars = SummaryChars(comment.Body);
      var check = new TrackerCommentCheck(missing.Count == 0 && chars >= MinSummaryChars, comment.Id, missing, chars, since);
      if (check.Ok) return check;
      if (best is null || missing.Count < best.Missing.Count
          || (missing.Count == best.Missing.Count && chars > best.SummaryChars))
        best = check;
    }
    return best ?? new TrackerCommentCheck(false, null, pullRequests, 0, since);
  }

  /// <summary>Abertura do ultimo PR; com PR sem data, nunca antes do inicio da execucao.</summary>
  /// <param name="pullRequests">PRs verificados.</param>
  /// <param name="executionStartedAt">Inicio da execucao.</param>
  public static DateTimeOffset? Since(IReadOnlyList<DeliveredPullRequest> pullRequests, DateTimeOffset? executionStartedAt)
  {
    var dates = pullRequests.Where(pr => pr.CreatedAt is not null).Select(pr => pr.CreatedAt!.Value).ToList();
    if (pullRequests.Any(pr => pr.CreatedAt is null) && executionStartedAt is { } started) dates.Add(started);
    return dates.Count == 0 ? null : dates.Max();
  }

  /// <summary>O texto cita o PR pela URL ou por <c>pullrequest/{id}</c>.</summary>
  /// <param name="body">Texto do comentario.</param>
  /// <param name="pullRequest">PR exigido.</param>
  public static bool Cites(string body, DeliveredPullRequest pullRequest)
  {
    if (pullRequest.Url is { Length: > 0 } url
        && body.Contains(url.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) return true;
    return Regex.IsMatch(body, $@"pullrequest/{pullRequest.Id.ToString(CultureInfo.InvariantCulture)}(?!\d)",
      RegexOptions.IgnoreCase);
  }

  /// <summary>Caracteres do texto sem as URLs, com espacos seguidos contando como um.</summary>
  /// <param name="body">Texto do comentario.</param>
  public static int SummaryChars(string body)
    => SpacesRegex().Replace(UrlRegex().Replace(body, " "), " ").Trim().Length;
}

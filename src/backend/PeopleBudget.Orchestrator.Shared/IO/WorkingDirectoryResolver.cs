namespace PeopleBudget.Orchestrator.Shared.IO;

/// <summary>
/// Resolvedor UNICO do working directory efetivo para spawn de CLIs: o primeiro candidato
/// informado que EXISTE no disco; sem candidato utilizavel, a raiz do repositorio hub
/// (<see cref="RepositoryRootLocator"/> — onde vivem AGENTS.md/.ai, o contexto que as CLIs
/// precisam enxergar); em ultimo caso, o cwd do processo.
///
/// <para>Este e o MECANISMO compartilhado. A POLITICA — quais candidatos entram e em que
/// ordem — e de cada chamador: o CliHub passa o Cli:WorkingDirectory do appsettings; o
/// ChatClientRouter passa o workspace da execucao antes dele. Manter a politica no dono do
/// contexto evita que esta biblioteca conheca options/requests das camadas de cima.</para>
/// </summary>
public static class WorkingDirectoryResolver
{
  /// <summary>Devolve o primeiro candidato nao vazio que existe como diretorio; senao a
  /// raiz do repo; senao o cwd do processo. Candidatos nulos/vazios sao ignorados.</summary>
  public static string Resolve(params string?[] preferredDirectories)
    => ResolveOrNull(preferredDirectories)
       ?? RepositoryRootLocator.TryLocate()
       ?? Directory.GetCurrentDirectory();

  /// <summary>
  /// Igual ao <see cref="Resolve"/>, mas SEM a queda para a raiz do hub: devolve null
  /// quando nenhum candidato existe.
  ///
  /// <para>Existe para quem NAO pode cair no repositorio do orquestrador. Um agente de
  /// workflow que nasce com cwd no hub enxerga o AGENTS.md e as skills <c>workflow-*</c>
  /// de la e assume o papel de orquestrador: em 03/08 o agente do passo 1 invocou a skill
  /// do proprio workflow, abriu uma mesa redonda com subagentes e criou uma segunda
  /// execucao no banco, enquanto o passo real esperava por uma resposta que nunca veio
  /// (RIC-227, Frente 7).</para>
  /// </summary>
  public static string? ResolveOrNull(params string?[] preferredDirectories)
  {
    foreach (var candidate in preferredDirectories)
    {
      if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
        return candidate;
    }

    return null;
  }

  /// <summary>Diz se o caminho e a raiz do repositorio hub (ou algo dentro dela) — o
  /// contexto que um agente de passo nao pode enxergar.</summary>
  public static bool IsInsideRepositoryRoot(string? path)
  {
    if (string.IsNullOrWhiteSpace(path))
      return false;

    var root = RepositoryRootLocator.TryLocate();
    if (string.IsNullOrWhiteSpace(root))
      return false;

    var normalizedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    var normalizedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

    return normalizedPath.Equals(normalizedRoot, StringComparison.OrdinalIgnoreCase)
           || normalizedPath.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
  }
}

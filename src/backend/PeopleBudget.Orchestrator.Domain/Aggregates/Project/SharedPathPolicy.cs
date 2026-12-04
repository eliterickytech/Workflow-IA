namespace PeopleBudget.Orchestrator.Domain.Aggregates.Project;

/// <summary>
/// Politica de caminho para DADO COMPARTILHADO (RIC-109): localizacao fisica de maquina nunca
/// mora em escopo compartilhado (banco/config global). O layout de disco de cada colaborador
/// difere; um caminho absoluto (<c>C:\Projetos\...</c>) so vale numa maquina.
///
/// O modelo (opcao A) resolve tudo por caminho relativo / juncao (<c>.ai/</c> e <c>data/</c>
/// apontam para o hub), coerente com <c>projects.path</c> do config, que ja e relativo
/// (<c>../hr-peoplebudget/...</c>). Caminho absoluto, quando necessario, vive em config pessoal.
/// </summary>
public static class SharedPathPolicy
{
  /// <summary>
  /// Caminho absoluto de maquina? Cobre drive do Windows (<c>C:\</c> / <c>C:/</c>), UNC
  /// (<c>\\server</c> / <c>//server</c>), raiz POSIX (<c>/xxx</c>) e raiz de drive corrente
  /// (<c>\xxx</c>). Relativo (<c>..</c>, <c>.ai/...</c>, <c>data/...</c>) e nulo/vazio nao sao.
  /// </summary>
  public static bool IsAbsoluteMachinePath(string? path)
  {
    if (string.IsNullOrWhiteSpace(path)) return false;
    var p = path.Trim();

    if (p.StartsWith(@"\\", System.StringComparison.Ordinal) || p.StartsWith("//", System.StringComparison.Ordinal))
      return true;
    if (p.Length >= 2 && char.IsLetter(p[0]) && p[1] == ':')
      return true;
    return p[0] is '/' or '\\';
  }
}

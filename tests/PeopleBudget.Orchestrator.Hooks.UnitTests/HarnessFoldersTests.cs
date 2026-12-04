using System.Reflection;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// As pastas dos harnesses guardam SO a configuracao de hook (RIC-274): nada de agente, skill,
/// servidor MCP ou historico de ISSUE. De MCP existe uma entrada so, a ponte para o gateway da
/// API.
///
/// <para>Ate aqui o <c>.gitignore</c> ignorava as quatro pastas inteiras e os arquivos de hook
/// entravam com <c>git add -f</c>. O mesmo atalho levou 195 KB de refinamento e licoes de ISSUE
/// para <c>.github/</c>, um agente para <c>.claude/agents/</c> e instrucoes de projeto para
/// <c>.github/project-instructions/</c>, sem que nada acusasse.</para>
/// </summary>
public class HarnessFoldersTests
{
  /// <summary>
  /// O que pode existir. <c>.claude/settings.local.json</c> e preferencia pessoal, ignorada pelo
  /// git; fica permitida para o teste nao falhar na maquina de quem a tem.
  ///
  /// <para><c>.claude/skills/**</c> e <c>.github/skills/**</c> sao PROJECAO do banco (processo
  /// `skills` da Sincronizacao do Ambiente, RIC-197/RIC-281): existem so no disco, ignoradas pelo
  /// git, e sao o unico jeito de Claude Code e Copilot descobrirem skill. Entrar aqui nao
  /// contraria a RIC-274: ela proibe CONTEUDO VERSIONADO nessas pastas, e isso o
  /// <c>.gitignore</c> continua garantindo. <c>.claude/launch.json</c> e estado local do Claude
  /// Code no VS Code.</para>
  ///
  /// <para><c>.codex/config.toml</c> segue o mesmo raciocinio: e a entrada do gateway MCP que a
  /// Sincronizacao do Ambiente projeta para o Codex (familia `mcp-config`), ignorada pelo git.</para>
  /// </summary>
  private static readonly Regex Allowed = new(
    @"^(?:\.claude/settings(?:\.local)?\.json"
    + @"|\.claude/launch\.json"
    + @"|\.claude/skills/.+"
    + @"|\.agents/skills/.+"
    + @"|\.codex/hooks\.json"
    + @"|\.codex/config\.toml"
    + @"|\.gemini/settings\.json"
    + @"|\.github/copilot-instructions\.md"
    + @"|\.github/skills/.+"
    + @"|\.github/hooks/[^/]+\.json)$",
    RegexOptions.IgnoreCase);

  private static readonly string[] HarnessFolders = [".agents", ".claude", ".codex", ".gemini", ".github"];

  [Fact]
  public void PastasDeHarness_SoTemConfiguracaoDeHook()
  {
    var root = RepositoryRoot();

    var stray = HarnessFolders
      .Select(folder => Path.Combine(root, folder))
      .Where(Directory.Exists)
      .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
      .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
      .Where(relative => !Allowed.IsMatch(relative))
      .ToList();

    Assert.True(
      stray.Count == 0,
      "Arquivo fora do permitido nas pastas de harness (so hook e o arquivo de entrada do "
      + $"Copilot): {string.Join(", ", stray)}. Historico de ISSUE vai em "
      + "data/<slug>/out/<ISSUE>/; agente, skill e instrucao vao em .ai/.");
  }

  private static string RepositoryRoot()
  {
    var directory = new DirectoryInfo(
      Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);

    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "CLAUDE.md"))
        && Directory.Exists(Path.Combine(directory.FullName, ".ai")))
        return directory.FullName;

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Raiz do repositorio nao encontrada.");
  }
}

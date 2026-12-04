using PeopleBudget.Orchestrator.Hooks.Domain.Shell;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: comecar a TRABALHAR sem atividade registrada e bloqueado.
///
/// <para>O gate do AGENTS.md secao 5.0 so tinha enforcement no Claude, porque so ele expoe
/// <c>UserPromptSubmit</c>. Nas outras tres CLIs o gate simplesmente nao existia — e o que
/// nao dispara nao protege. <c>PreToolUse</c> e o unico evento comum as quatro, entao e ali
/// que o gate precisa acontecer para valer em todas.</para>
///
/// <para>A diferenca de natureza importa: no prompt o gate INJETA contexto (sugestao, que o
/// agente pode ignorar); na ferramenta ele BLOQUEIA (exit 2, que o agente nao tem como
/// ignorar). Sem execucao registrada nao ha o que medir depois — nem tempo, nem tokens, nem
/// contagem de atividades no mes.</para>
///
/// <para>Ler nunca e bloqueado: ninguem deve precisar abrir atividade para inspecionar
/// codigo. O gatilho e a primeira acao que MUDA alguma coisa — escrever arquivo ou mexer no
/// git — porque e ali que o trabalho comeca de fato.</para>
///
/// <para>No shell, "mudar alguma coisa" nao e so git: ate a RIC-254 a regra so olhava
/// mutacao git, entao gravar arquivo com <c>cat &gt; arquivo</c> passava batido pelo mesmo
/// gate que bloqueava o <c>Write</c>. Os alvos de escrita da linha vem do
/// <see cref="ShellWriteTargets"/>.</para>
///
/// <para>PURA: (toolName, filePath, command) -> HookDecision.</para>
/// </summary>
public static partial class ActivityRegistrationRule
{
  /// <summary>Ferramentas de escrita de arquivo nas quatro CLIs. Claude usa Edit/Write/
  /// MultiEdit; Gemini usa write_file/replace; Codex usa apply_patch; Copilot varia com a
  /// versao. Comparacao case-insensitive e por nome exato.</summary>
  private static readonly string[] WriteTools =
  [
    "edit", "write", "multiedit", "notebookedit",
    "write_file", "replace", "edit_file", "update_file",
    "apply_patch", "str_replace", "create_file",
  ];

  /// <summary>
  /// Slug do projeto do PROPRIO orquestrador. Manutencao dele e o modo <c>Workflow</c> do
  /// AGENTS.md secao 0, que a secao 5.0 manda explicitamente rodar sem gate de atividade.
  /// </summary>
  public const string OrchestratorSlug = "workflowai";

  /// <summary>
  /// A sessao esta mantendo o proprio orquestrador? Nesse caso o gate nao se aplica.
  ///
  /// <para>Enquanto o hook nao sabia o modo (ate a RIC-254), ele bloqueava toda escrita sem
  /// excecao — e travou por completo a primeira tentativa de corrigir os proprios defeitos
  /// da plataforma, inclusive a escrita do relatorio. As tres saidas estavam fechadas ao
  /// mesmo tempo: <c>PEOPLEBUDGET_ADHOC</c> so vale se exportado ANTES de a CLI subir,
  /// <c>start-activity</c> exige Activity ja cadastrada, e gravar via Bash e o defeito que
  /// a mesma issue estava corrigindo.</para>
  /// </summary>
  /// <param name="projectSlug">Slug do projeto ativo da sessao.</param>
  public static bool IsOrchestratorMaintenance(string? projectSlug)
    => !string.IsNullOrWhiteSpace(projectSlug)
    && projectSlug.Trim().Equals(OrchestratorSlug, StringComparison.OrdinalIgnoreCase);

  /// <summary>Subcomandos git que mudam historico ou branch compartilhada. Ler o repositorio
  /// (status, log, diff) segue livre.</summary>
  private static readonly string[] GitMutations =
  [
    "commit", "push", "merge", "rebase", "cherry-pick", "revert", "reset",
  ];

  /// <summary>
  /// Mensagem de bloqueio da acao. Separada de <see cref="ActionRequiringRegistration"/>
  /// para que o hook so pague o custo do catalogo (chamada de API) quando for de fato
  /// bloquear — a esmagadora maioria dos disparos e ferramenta livre.
  /// </summary>
  /// <param name="action">Descricao da acao, vinda de <see cref="ActionRequiringRegistration"/>.</param>
  /// <param name="catalog">Bloco de catalogo de workflows ja formatado.</param>
  /// <param name="blockTemplate">Template do bloqueio (block-unregistered.md). Sem copia embutida: o
  /// texto duplicado no C# divergiu do .md e mandava subir a CLI no terminal, sem saida para o VS Code.</param>
  public static HookDecision Block(string action, string blockTemplate)
    => HookDecision.Block(TemplateText.Substitute(blockTemplate, ("ACTION", action)));

  /// <summary>
  /// Descricao da acao que exige atividade registrada, ou null quando a acao e livre.
  /// Avaliada apenas quando NAO ha execucao ativa — a checagem de execucao e do hook,
  /// que tem a porta de estado.
  /// </summary>
  /// <param name="toolName">Nome da ferramenta no payload do harness.</param>
  /// <param name="filePath">Arquivo alvo, quando a ferramenta escreve arquivo.</param>
  /// <param name="command">Linha de comando, quando a ferramenta e shell.</param>
  public static string? ActionRequiringRegistration(string? toolName, string? filePath, string? command)
  {
    if (IsWriteTool(toolName))
    {
      if (IsOwnStateFile(filePath) || IsHarnessPrivateState(filePath)) return null;

      return string.IsNullOrWhiteSpace(filePath)
        ? "Escrita de arquivo"
        : $"Escrita em '{filePath}'";
    }

    var git = FirstGitMutation(command);
    if (git is not null) return $"'git {git}'";

    var dotnet = FirstDotnetProjectMutation(command);
    if (dotnet is not null) return $"'dotnet {dotnet}'";

    var written = ShellWriteTargets.Extract(command);
    var alvo = written.FirstOrDefault(caminho => !IsOwnStateFile(caminho) && !IsHarnessPrivateState(caminho));
    return alvo is null ? null : $"Escrita em '{alvo}'";
  }

  /// <summary>Subcomandos do <c>dotnet</c> que reescrevem solution ou projeto.</summary>
  private static readonly string[] DotnetProjectMutations = ["sln", "add", "remove", "new"];

  /// <summary>
  /// Primeiro subcomando do <c>dotnet</c> que muda solution ou projeto, ou null (RIC-272).
  ///
  /// <para>Em 23/09/2026 o gate barrou uma escrita num arquivo de memoria FORA do repositorio e
  /// deixou passar <c>dotnet sln remove</c>, que reescreveu a <c>.sln</c> DENTRO dele: o shell
  /// so era olhado por redirecionamento e por <c>git</c>, e a ferramenta que grava o arquivo por
  /// conta propria passava. Mesma segmentacao do <see cref="FirstGitMutation"/>: so conta
  /// quando <c>dotnet</c> e o primeiro token do segmento.</para>
  /// </summary>
  private static string? FirstDotnetProjectMutation(string? command)
  {
    if (string.IsNullOrWhiteSpace(command)) return null;

    foreach (var segment in ShellCommandParser.SplitSegments(command))
    {
      var tokens = ShellCommandParser.Tokenize(segment);
      if (tokens.Count < 2 || !tokens[0].Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        continue;

      var sub = tokens[1].ToLowerInvariant();
      if (DotnetProjectMutations.Contains(sub))
        return sub;
    }

    return null;
  }

  /// <summary>
  /// O alvo e estado PRIVADO do harness no perfil do usuario — memoria e configuracao pessoal
  /// da CLI (<c>~/.claude/</c>, <c>~/.codex/</c>, <c>~/.gemini/</c>, <c>~/.copilot/</c>)?
  ///
  /// <para>Nao e trabalho de atividade: e a CLI cuidando da propria memoria. Em 23/09/2026 o
  /// gate barrou a gravacao de um arquivo de memoria do Claude em
  /// <c>C:\Users\...\.claude\projects\...\memory\</c>, fora de qualquer repositorio.</para>
  ///
  /// <para>O recorte e o PERFIL do usuario, nao "fora do repositorio": escrever num repositorio
  /// irmao (<c>..\hr-peoplebudget-management</c>) continua exigindo atividade, e a pasta
  /// <c>.claude/</c> de DENTRO do repositorio e configuracao do projeto, nao memoria pessoal.</para>
  /// </summary>
  /// <param name="path">Caminho alvo da escrita.</param>
  private static bool IsHarnessPrivateState(string? path)
    => !string.IsNullOrWhiteSpace(path)
    && HarnessPrivateStateRegex().IsMatch(path.Replace('\\', '/').Trim('"', '\''));

  [System.Text.RegularExpressions.GeneratedRegex(
    @"^(?:~|\$HOME|\$env:USERPROFILE|[A-Za-z]:/Users/[^/]+|/Users/[^/]+|/home/[^/]+|/c/Users/[^/]+)/\.(?:claude|codex|gemini|copilot)/",
    System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
  private static partial System.Text.RegularExpressions.Regex HarnessPrivateStateRegex();

  /// <summary>Arquivos de estado que o proprio guardrail consulta para decidir.</summary>
  private static readonly string[] OwnStateFiles =
  [
    "active-execution.json",
    "active-project.json",
  ];

  /// <summary>
  /// O alvo da escrita e o arquivo de estado que este guardrail usa para decidir?
  ///
  /// <para><b>Bloquear essa escrita e um impasse fechado.</b> O gate exige execucao
  /// registrada; a execucao so fica registrada quando o estado e gravado; e a gravacao do
  /// estado era barrada pelo proprio gate. Em 07/09/2026 isso prendeu uma sessao inteira: o
  /// arquivo foi removido para destravar outro guardrail e nao havia como devolve-lo — nem por
  /// shell, nem por ferramenta de escrita, nem pela tool oficial. A unica saida foi humana.</para>
  ///
  /// <para>Liberar nao abre brecha: registrar atividade e exatamente o que o gate quer que
  /// aconteca, e quem grava o estado sem execucao real no portal e a propria
  /// <c>track_activity</c>, que ja recusa faze-lo ("destravar os guardrails seria mentir para
  /// eles"). O guardrail que se protege da sua propria cura protege errado.</para>
  /// </summary>
  /// <param name="path">Caminho alvo da escrita.</param>
  /// <returns>True quando o alvo e um arquivo de estado do proprio guardrail.</returns>
  private static bool IsOwnStateFile(string? path)
  {
    if (string.IsNullOrWhiteSpace(path)) return false;

    var normalizado = path.Replace('\\', '/').TrimEnd('/');
    var nome = normalizado[(normalizado.LastIndexOf('/') + 1)..];

    return OwnStateFiles.Contains(nome, StringComparer.OrdinalIgnoreCase)
      && normalizado.Contains(".peoplebudget/", StringComparison.OrdinalIgnoreCase);
  }

  private static bool IsWriteTool(string? toolName)
    => !string.IsNullOrWhiteSpace(toolName)
    && WriteTools.Contains(toolName.Trim(), StringComparer.OrdinalIgnoreCase);

  /// <summary>
  /// Primeiro subcomando git mutante da linha, ou null. Segmenta por
  /// <c>&amp;&amp;</c>/<c>;</c>/<c>|</c> respeitando aspas (mesma precisao do
  /// commit_no_verify_enforcer): so conta quando <c>git</c> e o primeiro token do segmento,
  /// para nao casar a palavra dentro de uma mensagem ou de um echo.
  /// </summary>
  private static string? FirstGitMutation(string? command)
  {
    if (string.IsNullOrWhiteSpace(command)) return null;

    foreach (var segment in ShellCommandParser.SplitSegments(command))
    {
      var tokens = ShellCommandParser.Tokenize(segment);
      if (tokens.Count < 2 || !tokens[0].Equals("git", StringComparison.OrdinalIgnoreCase))
        continue;

      var sub = tokens[1].ToLowerInvariant();
      if (GitMutations.Contains(sub))
        return sub;

      if ((sub == "checkout" || sub == "switch") && tokens.Any(IsBranchCreationFlag))
        return $"{sub} -b";
    }

    return null;
  }

  private static bool IsBranchCreationFlag(string token)
    => token is "-b" or "-B" or "-c" or "-C";
}

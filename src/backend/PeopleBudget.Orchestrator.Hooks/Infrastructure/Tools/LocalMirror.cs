using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>
/// Espelho da execucao em <c>~/.peoplebudget/users/{userId}/tracking/{ISSUE}.json</c>
/// (JsonNode, AOT-safe).
///
/// <para>Mora na home do usuario, e nao mais sob a raiz do repositorio, para ter o MESMO
/// escopo do estado da execucao ativa (RIC-240). Enquanto os dois divergiam, uma atividade
/// iniciada no repositorio principal e continuada num worktree perdia o espelho no caminho:
/// o <c>start-step</c> procurava na raiz do worktree, nao achava e recusava com "atividade nao
/// iniciada" — mesmo com a execucao registrada, ativa e visivel no portal.</para>
///
/// <para>A RIC-260 desceu o espelho para <c>users/{userId}</c>, alinhando-o ao
/// <c>active-execution.json</c>, que ja era segregado. Enquanto o espelho ficou global, o
/// tracking de uma conta era visivel — e sobrescrivivel — pelas demais contas da mesma
/// maquina; na maquina onde isto foi escrito sao cinco.</para>
///
/// <para>Nao ha perda de versionamento nisso: <c>data/**</c> ja era gitignored (com excecao
/// apenas para <c>.md</c>), entao o espelho nunca foi artefato do repositorio — apenas
/// parecia, por morar ao lado dos documentos da atividade.</para>
/// </summary>
/// <param name="paths">Raiz e slug do projeto, usados SO para localizar o espelho legado.</param>
/// <param name="homeDirectory">
/// Raiz do <c>.peoplebudget</c>. Injetavel porque <c>GetFolderPath(UserProfile)</c> ignora a
/// variavel <c>USERPROFILE</c> no Windows: teste que escreve em pasta de perfil sem caminho
/// parametrizavel destroi o estado real de quem o executa.
/// </param>
/// <param name="sessions">
/// Resolve o dono do espelho. Ausente (ou sem sessao legivel), o caminho degrada para a raiz
/// da home — que e onde o espelho vivia antes desta mudanca.
/// </param>
public sealed class LocalMirror(
  IProjectPaths paths,
  string? homeDirectory = null,
  IUserSessionReader? sessions = null) : ILocalMirror
{
  private readonly string _home = homeDirectory
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peoplebudget");

  public string PathFor(string issue)
  {
    var userId = CurrentUserId();
    return userId is null
      ? SharedPathFor(issue)
      : Path.Combine(_home, "users", userId.Value.ToString("D"), "tracking", $"{issue}.json");
  }

  /// <summary>Usuario da sessao corrente, ou null quando nao ha sessao legivel.</summary>
  /// <returns>Id do dono do espelho.</returns>
  private Guid? CurrentUserId()
  {
    try { return sessions?.Resolve().Session?.UserId; }
    catch (Exception) { return null; }
  }

  /// <summary>
  /// Caminho global usado entre a RIC-240 e a RIC-260. Consultado na leitura e apagado no
  /// encerramento, para que uma atividade iniciada na versao anterior nao fique orfa.
  /// </summary>
  /// <param name="issue">Chave da ISSUE.</param>
  private string SharedPathFor(string issue)
    => Path.Combine(_home, "tracking", $"{issue}.json");

  /// <summary>
  /// Caminho onde o espelho vivia antes da RIC-240. Consultado apenas na leitura, para adotar
  /// atividades que ja estavam em curso quando esta versao entrou.
  /// </summary>
  /// <param name="issue">Chave da ISSUE.</param>
  private string LegacyPathFor(string issue)
    => Path.Combine(paths.Root, "data", paths.Slug, "out", issue, "tracking.json");

  /// <summary>
  /// Carrega o espelho. Sem o arquivo novo, ADOTA os antigos — leitura apenas: nada e copiado
  /// nem mantido em sincronia, e o primeiro <see cref="Save"/> seguinte encerra o assunto
  /// gravando no caminho novo. A alternativa, migrar tudo de uma vez, mexeria em arquivos de
  /// ISSUEs que ninguem vai tocar de novo.
  /// </summary>
  /// <param name="issue">Chave da ISSUE.</param>
  public JsonObject Load(string issue)
    => Read(PathFor(issue)) ?? Read(SharedPathFor(issue)) ?? Read(LegacyPathFor(issue)) ?? new JsonObject();

  public void Save(string issue, JsonObject state)
  {
    var path = PathFor(issue);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, state.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
  }

  /// <summary>
  /// Apaga o espelho em TODOS os caminhos conhecidos. Varrer os tres importa: deixar o global
  /// ou o legado para tras faria o <see cref="Load"/> seguinte adota-lo e ressuscitar como
  /// ativa uma atividade ja encerrada.
  /// </summary>
  /// <param name="issue">Chave da ISSUE.</param>
  public void Delete(string issue)
  {
    foreach (var path in new[] { PathFor(issue), SharedPathFor(issue), LegacyPathFor(issue) })
    {
      try { File.Delete(path); }
      catch (Exception) { }
    }
  }

  /// <summary>Documento do caminho, ou null quando ausente, ilegivel ou corrompido.</summary>
  /// <param name="path">Caminho absoluto do arquivo.</param>
  private static JsonObject? Read(string path)
  {
    try
    {
      if (File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is JsonObject obj)
        return obj;
    }
    catch (Exception) { }
    return null;
  }
}

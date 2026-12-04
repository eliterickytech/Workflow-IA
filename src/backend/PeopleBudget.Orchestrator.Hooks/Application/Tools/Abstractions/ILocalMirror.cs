using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>
/// Espelho local da execucao em <c>~/.peoplebudget/tracking/{ISSUE}.json</c> — mantido pelo
/// <c>track_activity</c> como fallback offline (o workflow nao aborta se a API cair).
/// Substitui <c>load_local_state</c>/<c>save_local_state</c> do .py.
///
/// <para>O escopo e o USUARIO, o mesmo do estado da execucao ativa (RIC-240). Antes o espelho
/// vivia sob a raiz do repositorio, e a divergencia de escopo quebrava toda atividade
/// conduzida em worktree: iniciada numa raiz, continuada em outra, o espelho sumia no
/// caminho.</para>
///
/// <para>A implementacao ADOTA, na leitura, o espelho legado em
/// <c>{root}/data/{slug}/out/{ISSUE}/tracking.json</c> quando o novo ainda nao existir — e
/// so por isso a porta ainda depende da raiz do projeto. Essa adocao e temporaria: sai quando
/// nao houver mais atividade viva iniciada antes da mudanca.</para>
/// </summary>
public interface ILocalMirror
{
  /// <summary>Caminho onde o espelho da ISSUE e GRAVADO (sempre o novo).</summary>
  /// <param name="issue">Chave da ISSUE.</param>
  string PathFor(string issue);

  /// <summary>Documento do espelho; vazio quando nao houver nenhum dos dois caminhos.</summary>
  /// <param name="issue">Chave da ISSUE.</param>
  JsonObject Load(string issue);

  /// <summary>Grava o documento no caminho novo, criando o diretorio se faltar.</summary>
  /// <param name="issue">Chave da ISSUE.</param>
  /// <param name="state">Documento completo do espelho.</param>
  void Save(string issue, JsonObject state);

  /// <summary>
  /// Remove o espelho da ISSUE. Silencioso quando ja nao existe. Chamado no encerramento da
  /// atividade: o historico dela passa a viver na API, e o rastro local deixa de ter dono.
  /// </summary>
  /// <param name="issue">Chave da ISSUE.</param>
  void Delete(string issue);
}

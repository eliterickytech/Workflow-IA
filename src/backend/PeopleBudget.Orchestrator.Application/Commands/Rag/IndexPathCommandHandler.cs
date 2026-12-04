using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Commands.Rag;

/// <summary>
/// Le o caminho do disco e entrega cada arquivo ao indexador.
///
/// <para>Arquivo inexistente NAO lanca: devolve resultado zerado. Quem indexa costuma passar
/// caminho vindo de configuracao, e derrubar a chamada por uma pasta que ainda nao existe
/// transformaria um aviso em falha de operacao.</para>
/// </summary>
public sealed class IndexPathCommandHandler(IDocumentIndexer indexer, IRagProjectScopeResolver? scopeResolver = null)
  : IRequestHandler<IndexPathCommand, IndexPathResult>
{
  private static readonly string[] DefaultExtensions = [".md", ".txt", ".json", ".yaml", ".yml"];

  public async Task<IndexPathResult> Handle(IndexPathCommand command, CancellationToken ct)
  {
    var scope = scopeResolver is null ? null : await scopeResolver.ResolveAsync([command.ProjectId.ToString()], ct);
    var extensoes = command.Extensions is { Count: > 0 }
      ? command.Extensions.Select(e => e.StartsWith('.') ? e : "." + e).ToArray()
      : DefaultExtensions;

    var arquivos = ResolveFiles(command.Path, command.Recursive, extensoes, out var ignorados);
    var ids = new List<string>(arquivos.Count);

    foreach (var arquivo in arquivos)
    {
      ct.ThrowIfCancellationRequested();

      string conteudo;
      try
      {
        conteudo = await File.ReadAllTextAsync(arquivo, ct);
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
      {
        ignorados++;
        continue;
      }

      if (string.IsNullOrWhiteSpace(conteudo))
      {
        ignorados++;
        continue;
      }

      var id = await indexer.IndexAsync(
        conteudo,
        arquivo.Replace('\\', '/'),
        command.Category,
        scope is null ? new Dictionary<string, string> { ["projectId"] = command.ProjectId.ToString("D") }
          : new Dictionary<string, string> { ["projectId"] = command.ProjectId.ToString("D"), ["projectScope"] = scope.Slugs.Single(), ["shared"] = "false" },
        ERAGDocumentType.Documentation,
        ct);

      ids.Add(id.ToString());
    }

    return new IndexPathResult(ids.Count, ignorados, ids);
  }

  /// <summary>
  /// Arquivos que o caminho representa. Caminho ausente devolve lista vazia — ver o resumo
  /// da classe sobre por que isso nao lanca.
  /// </summary>
  /// <param name="path">Arquivo ou pasta.</param>
  /// <param name="recursive">Descer em subpastas.</param>
  /// <param name="extensoes">Extensoes aceitas.</param>
  /// <param name="ignorados">Quantos foram descartados por extensao.</param>
  /// <returns>Caminhos absolutos dos arquivos elegiveis.</returns>
  private static List<string> ResolveFiles(
    string path, bool recursive, string[] extensoes, out int ignorados)
  {
    ignorados = 0;

    if (File.Exists(path))
      return extensoes.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
        ? [path]
        : Enumerable.Empty<string>().ToList();

    if (!Directory.Exists(path))
      return [];

    var opcao = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
    var todos = Directory.GetFiles(path, "*.*", opcao);
    var elegiveis = todos
      .Where(f => extensoes.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
      .ToList();

    ignorados = todos.Length - elegiveis.Count;
    return elegiveis;
  }
}

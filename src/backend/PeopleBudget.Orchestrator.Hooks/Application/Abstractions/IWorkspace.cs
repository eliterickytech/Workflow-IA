namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Porta do filesystem do workspace (raiz do repo, docs de escopo,
/// memoria do harness). Toda falha degrada para null/vazio.
/// </summary>
public interface IWorkspace
{
  string ProjectRoot { get; }

  /// <summary>Slug do projeto ativo (RIC-95): prefixa <c>data/{slug}/**</c>.</summary>
  string Slug { get; }

  string? ReadFile(string absolutePath);
  bool FileExists(string absolutePath);
  long FileSize(string absolutePath);
  bool DirectoryExists(string absolutePath);

  /// <summary>Arquivos que casam com o padrao, recursivamente. Diretorio inexistente ou sem
  /// permissao devolve lista vazia — hook nao quebra sessao por causa de disco.</summary>
  IReadOnlyList<string> ListFiles(string absoluteDir, string pattern);

  /// <summary>Diretorio de memoria do harness: {root}/data/memory ou o legado
  /// ~/.claude/projects/&lt;slug&gt;/memory. Null se nenhum existir.</summary>
  string? FindMemoryDir();

  /// <summary>Repositorios ativos no Portal: nome e caminho absoluto, quando cadastrado.
  /// Null quando nao foi possivel consultar o projeto desta sessao.</summary>
  IReadOnlyDictionary<string, string>? ProjectRepositories();

  /// <summary>Ultima gravacao do arquivo em UTC, ou null se ele nao existe.</summary>
  DateTime? LastWriteUtc(string absolutePath);

  /// <summary>Grava o arquivo (cria a pasta). False em qualquer falha: quem chama segue sem o
  /// registro, nunca quebra o hook.</summary>
  bool WriteFile(string absolutePath, string content);
}

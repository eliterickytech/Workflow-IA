using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

/// <summary>Conteudo de ~/.peoplebudget/workspace.json (RIC-219).</summary>
public sealed record WorkspaceRecord(
  string ProjectId,
  string ProjectName,
  string SubProjectId,
  string SubProjectName,
  string Path,
  string SyncedAtUtc);

/// <summary>
/// Caminho do subprojeto PADRAO materializado em <c>~/.peoplebudget/workspace.json</c>
/// (RIC-219).
///
/// Existe porque o guardrail precisa achar a pasta <c>.ai/</c> quando NADA mais aponta
/// para ela: a variavel do harness so existe dentro do Claude Code, e subir a arvore
/// so funciona se o processo ja nasceu dentro do repo. Este arquivo e o terceiro
/// fallback — e o unico que sobrevive a estar fora do repo.
///
/// Escrito exclusivamente pelo subcomando <c>sync-workspace</c> (componente LOCAL).
/// A leitura e OFFLINE por contrato: hook nunca chama API para decidir se bloqueia.
/// </summary>
public static class WorkspaceFile
{
  private static string Home
    => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peoplebudget");

  public static string FilePath => Path.Combine(Home, "workspace.json");

  /// <summary>
  /// Raiz do repositorio segundo o arquivo, ou null. Null tambem quando o caminho
  /// gravado nao existe mais ou perdeu a <c>.ai/</c> — caminho podre e PIOR que
  /// caminho ausente, porque faz o hook carregar catalogo de um repo errado em
  /// silencio. Quem chama trata os dois casos como "nao sei onde e".
  /// </summary>
  public static string? ResolveRepoRoot()
  {
    var record = Read();
    if (record is null) return null;
    return IsUsable(record.Path) ? record.Path : null;
  }

  /// <summary>Um caminho so serve se ainda existir E ainda contiver a <c>.ai/</c>.</summary>
  public static bool IsUsable(string? path)
  {
    if (string.IsNullOrWhiteSpace(path)) return false;
    try
    {
      return Directory.Exists(path) && Directory.Exists(Path.Combine(path, ".ai"));
    }
    catch (Exception)
    {
      return false;
    }
  }

  public static WorkspaceRecord? Read()
  {
    try
    {
      if (!File.Exists(FilePath)) return null;
      if (JsonNode.Parse(File.ReadAllText(FilePath)) is not JsonObject json) return null;

      var path = Str(json["path"]);
      if (string.IsNullOrWhiteSpace(path)) return null;

      return new WorkspaceRecord(
        Str(json["projectId"]) ?? string.Empty,
        Str(json["projectName"]) ?? string.Empty,
        Str(json["subProjectId"]) ?? string.Empty,
        Str(json["subProjectName"]) ?? string.Empty,
        path,
        Str(json["syncedAtUtc"]) ?? string.Empty);
    }
    catch (Exception)
    {
      return null;
    }
  }

  /// <summary>Grava o arquivo. Retorna false em falha de IO — o chamador reporta,
  /// mas nada no sistema para por causa disso.</summary>
  public static bool Write(WorkspaceRecord record)
  {
    try
    {
      Directory.CreateDirectory(Home);
      var json = new JsonObject
      {
        ["projectId"] = record.ProjectId,
        ["projectName"] = record.ProjectName,
        ["subProjectId"] = record.SubProjectId,
        ["subProjectName"] = record.SubProjectName,
        ["path"] = record.Path,
        ["syncedAtUtc"] = record.SyncedAtUtc,
      };
      File.WriteAllText(FilePath, json.ToJsonString(
        new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
      return true;
    }
    catch (Exception)
    {
      return false;
    }
  }

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}

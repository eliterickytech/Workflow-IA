namespace PeopleBudget.Orchestrator.Application.Models.DbScripts;

/// <summary>
/// Script de banco do produto cadastrado no Portal e executado pelas tools <c>db_script_*</c> dos
/// servidores <c>mongodb-dev</c> e <c>mongodb-prod</c>.
///
/// <para>O script NAO e texto mongosh: e uma lista de passos estruturados (pipeline de agregacao
/// ou escrita tipada) com placeholders <c>{"$param":"Nome"}</c>. O valor do parametro entra no
/// BSON ja convertido para o tipo declarado (GUID sempre CSUUID), nunca colado como texto, entao
/// nao ha como injetar codigo por um parametro. O texto original importado do repositorio
/// <c>hr-peoplebudget-workflow</c> fica em <see cref="LegacySource"/> so como referencia para a
/// conversao.</para>
/// </summary>
public sealed record DbScript(
  Guid Id,
  Guid? ProjectId,
  string Key,
  string Name,
  string Description,
  string Category,
  int Version,
  bool IsActive,
  IReadOnlyList<string> Capabilities,
  IReadOnlyList<string> Environments,
  IReadOnlyList<DbScriptParameter> Parameters,
  IReadOnlyList<DbScriptStep> Steps,
  string? LegacySource,
  Guid CreatedBy,
  DateTime CreatedAt,
  Guid? UpdatedBy,
  DateTime UpdatedAt)
{
  public bool Can(string capability) => Capabilities.Contains(capability, StringComparer.OrdinalIgnoreCase);
  public bool Writes => Steps.Any(s => DbScriptStepKinds.IsWrite(s.Kind));
  public bool AllowsEnvironment(string environment) => Environments.Contains(environment, StringComparer.OrdinalIgnoreCase);
  public bool IsDatadog => Steps.Any(s => s.Kind == DbScriptStepKinds.DatadogRumViews);
}

/// <summary>Parametro tipado. <see cref="Type"/> e um de <see cref="DbScriptParameterTypes"/>.</summary>
public sealed record DbScriptParameter(string Name, string Type, bool Required, string? Label, string? Description);

/// <summary>
/// Passo do script. <see cref="Kind"/> <c>aggregate</c> usa <see cref="Pipeline"/>; as escritas
/// (<c>deleteMany</c>, <c>updateMany</c>, <c>updateOne</c>) usam <see cref="Filter"/> e, nas
/// atualizacoes, <see cref="Update"/>. Os tres sao JSON (aceita <c>CSUUID("...")</c> e
/// <c>ISODate("...")</c>). <see cref="Columns"/> fixa a ordem das colunas do CSV.
/// </summary>
public sealed record DbScriptStep(
  string Id,
  string Kind,
  string Collection,
  string? Pipeline,
  string? Filter,
  string? Update,
  IReadOnlyList<string>? Columns);

public static class DbScriptCapabilities
{
  public const string Read = "read";
  public const string Extraction = "extraction";
  public const string Write = "write";
  public static readonly IReadOnlyList<string> All = [Read, Extraction, Write];
}

public static class DbScriptEnvironments
{
  public const string Dev = "dev";
  public const string Prod = "prod";
  public static readonly IReadOnlyList<string> All = [Dev, Prod];
}

public static class DbScriptStepKinds
{
  public const string Aggregate = "aggregate";
  public const string DatadogRumViews = "datadogRumViews";
  public const string DeleteMany = "deleteMany";
  public const string UpdateMany = "updateMany";
  public const string UpdateOne = "updateOne";
  public static readonly IReadOnlyList<string> All = [Aggregate, DatadogRumViews, DeleteMany, UpdateMany, UpdateOne];

  public static bool IsWrite(string kind)
    => kind is DeleteMany or UpdateMany or UpdateOne;
}

public static class DbScriptParameterTypes
{
  public const string Guid = "guid";
  public const string GuidList = "guid[]";
  public const string String = "string";
  public const string StringList = "string[]";
  public const string Int = "int";
  public const string IntList = "int[]";
  public const string Bool = "bool";
  public const string Date = "date";
  public static readonly IReadOnlyList<string> All = [Guid, GuidList, String, StringList, Int, IntList, Bool, Date];
}

/// <summary>Versao gravada a cada edicao: a execucao registra qual versao rodou.</summary>
public sealed record DbScriptVersion(Guid Id, Guid ScriptId, int Version, DbScript Snapshot, Guid ChangedBy, DateTime ChangedAt);

public static class DbScriptRunModes
{
  /// <summary>Leitura com gravacao do resultado em CSV (scripts de leitura).</summary>
  public const string Extract = "extract";
  /// <summary>Simula a escrita: gera o backup do que seria afetado e conta, sem gravar.</summary>
  public const string DryRun = "dryRun";
  /// <summary>Grava, depois de um dry-run concluido com os mesmos dados.</summary>
  public const string Apply = "apply";
  public static readonly IReadOnlyList<string> All = [Extract, DryRun, Apply];
}

public static class DbScriptRunStatuses
{
  public const string Queued = "queued";
  public const string Running = "running";
  public const string Succeeded = "succeeded";
  public const string Failed = "failed";
  public const string Cancelled = "cancelled";

  public static bool IsFinal(string status) => status is Succeeded or Failed or Cancelled;
}

/// <summary>Arquivo gerado pela execucao (extracao ou backup de escrita).</summary>
public sealed record DbScriptRunFile(string StepId, string Path, long Rows, string Role);

/// <summary>Resultado de um passo de escrita: no dry-run, quantos seriam afetados.</summary>
public sealed record DbScriptWriteResult(string StepId, string Kind, long Matched, long Modified, long Deleted, bool Simulated);

/// <summary>Andamento: <see cref="Percent"/> 0..100 sobre o total contado antes de exportar.</summary>
public sealed record DbScriptRunProgress(int Percent, long Processed, long Total, string? StepId);

/// <summary>Periodo absoluto efetivamente consultado, preservando os parametros pedidos pelo usuario.</summary>
public sealed record DbScriptReadWindow(DateTime From, DateTime To);

/// <summary>Execucao de um script, persistida em <c>db_script_runs</c>. <see cref="Host"/> e o processo que a
/// enfileirou e vai roda-la (API ou Worker): ao reiniciar, cada um so fecha as proprias.</summary>
public sealed record DbScriptRun(
  Guid Id,
  Guid ProjectId,
  Guid ScriptId,
  string ScriptKey,
  int ScriptVersion,
  string Environment,
  string Tenant,
  string TenantDatabase,
  IReadOnlyDictionary<string, string> Parameters,
  string Mode,
  Guid? DryRunId,
  string? Issue,
  string OutputDirectory,
  string Status,
  DbScriptRunProgress Progress,
  IReadOnlyList<DbScriptRunFile> Files,
  IReadOnlyList<DbScriptWriteResult> WriteResults,
  Guid RequestedBy,
  string Origin,
  string Host,
  DateTime CreatedAt,
  DateTime? StartedAt,
  DateTime? FinishedAt,
  string? Error,
  DbScriptReadWindow? ReadWindow = null);

/// <summary>Pedido de execucao vindo do Portal ou da tool.</summary>
/// <param name="Parameters">Valores crus por nome; a conversao para o tipo do parametro e do servico.</param>
/// <param name="OutputPath">Pasta de destino. Obrigatoria quando nao ha <paramref name="Issue"/>.</param>
public sealed record DbScriptRunRequest(
  Guid ProjectId,
  string ScriptKey,
  string Environment,
  string Tenant,
  IReadOnlyDictionary<string, System.Text.Json.JsonElement> Parameters,
  string Mode,
  Guid? DryRunId,
  string? Issue,
  string? OutputPath,
  string Origin);

/// <summary>Quem pede: usuario e perfil, para a regra de acesso dos scripts.</summary>
public sealed record DbScriptActor(Guid UserId, bool CanUseScripts);

/// <summary>Dados para criar ou editar um script.</summary>
public sealed record DbScriptInput(
  string Key,
  string Name,
  string? Description,
  string? Category,
  bool IsActive,
  IReadOnlyList<string> Capabilities,
  IReadOnlyList<string> Environments,
  IReadOnlyList<DbScriptParameter> Parameters,
  IReadOnlyList<DbScriptStep> Steps);

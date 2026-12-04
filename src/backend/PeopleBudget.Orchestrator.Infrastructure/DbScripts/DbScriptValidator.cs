using System.Text.RegularExpressions;
using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// Confere a definicao do script antes de gravar. As mesmas regras valem no Portal e na carga
/// inicial: o que passa aqui roda sem surpresa de sintaxe na hora da execucao.
///
/// <para>Script inativo pode ficar sem passos: e o estado dos scripts importados do repositorio
/// antigo, com o texto mongosh em <c>legacySource</c> esperando a conversao.</para>
/// </summary>
public static partial class DbScriptValidator
{
  [GeneratedRegex("^[a-z0-9][a-z0-9.-]{1,119}$")]
  private static partial Regex KeyPattern();

  [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,63}$")]
  private static partial Regex NamePattern();

  /// <summary>Lista de problemas; vazia quando o script e valido.</summary>
  public static IReadOnlyList<string> Validate(DbScriptInput input)
  {
    var errors = new List<string>();

    if (!KeyPattern().IsMatch(input.Key ?? string.Empty))
      errors.Add("Chave invalida: use minusculas, numeros, ponto e hifen (ex.: simulation-management.lista-simulacao-gestor).");
    if (string.IsNullOrWhiteSpace(input.Name))
      errors.Add("Nome obrigatorio.");

    foreach (var capability in input.Capabilities.Where(c => !DbScriptCapabilities.All.Contains(c)))
      errors.Add($"Competencia '{capability}' desconhecida. Use: {string.Join(", ", DbScriptCapabilities.All)}.");
    if (input.Environments.Count == 0)
      errors.Add("Informe ao menos um ambiente (dev, prod).");
    foreach (var environment in input.Environments.Where(e => !DbScriptEnvironments.All.Contains(e)))
      errors.Add($"Ambiente '{environment}' desconhecido. Use: {string.Join(", ", DbScriptEnvironments.All)}.");

    var declared = new HashSet<string>(StringComparer.Ordinal);
    foreach (var parameter in input.Parameters)
    {
      if (!NamePattern().IsMatch(parameter.Name ?? string.Empty))
        errors.Add($"Parametro '{parameter.Name}': nome invalido (letras, numeros e _).");
      else if (!declared.Add(parameter.Name!))
        errors.Add($"Parametro '{parameter.Name}' declarado mais de uma vez.");
      if (!DbScriptParameterTypes.All.Contains(parameter.Type))
        errors.Add($"Parametro '{parameter.Name}': tipo '{parameter.Type}' desconhecido. Use: {string.Join(", ", DbScriptParameterTypes.All)}.");
    }

    if (input.IsActive && input.Steps.Count == 0)
      errors.Add("Script ativo precisa de ao menos um passo.");

    var used = new HashSet<string>(StringComparer.Ordinal);
    var aggregateSteps = new HashSet<string>(StringComparer.Ordinal);
    var stepIds = new HashSet<string>(StringComparer.Ordinal);
    foreach (var step in input.Steps)
    {
      var label = $"Passo '{step.Id}'";
      if (!NamePattern().IsMatch(step.Id ?? string.Empty))
        errors.Add($"{label}: id invalido (letras, numeros e _).");
      else if (!stepIds.Add(step.Id!))
        errors.Add($"{label}: id repetido.");
      if (step.Kind != DbScriptStepKinds.DatadogRumViews && string.IsNullOrWhiteSpace(step.Collection))
        errors.Add($"{label}: colecao obrigatoria.");
      if (!DbScriptStepKinds.All.Contains(step.Kind))
      {
        errors.Add($"{label}: tipo '{step.Kind}' desconhecido. Use: {string.Join(", ", DbScriptStepKinds.All)}.");
        continue;
      }

      try
      {
        if (step.Kind == DbScriptStepKinds.DatadogRumViews)
        {
          used.UnionWith(DbScriptTemplate.ParametersUsed(DatadogRumDefinition.Template(step)));
          if (input.Steps.Count != 1 || !input.Environments.SequenceEqual(new[] { DbScriptEnvironments.Prod }))
            throw new ArgumentException("Extracao Datadog exige um unico passo RUM, somente em PROD; nao mistura operacoes MongoDB.");
          if (step.Filter is not null || step.Update is not null)
            throw new ArgumentException("Extracao Datadog nao aceita filtros ou updates MongoDB.");
          if (step.Columns is not { Count: > 0 } || step.Columns.Except(DatadogRumDefinition.Columns).Any())
            throw new ArgumentException("Informe as colunas do relatorio de acessos RUM.");
        }
        else if (step.Kind == DbScriptStepKinds.Aggregate)
        {
          var pipeline = Parse(step.Pipeline, $"{label}: pipeline");
          if (pipeline is not BsonArray stages)
            throw new ArgumentException($"{label}: o pipeline deve ser um array de estagios.");
          if (AggregationStageGuard.Validate(stages) is { } rejection)
            throw new ArgumentException($"{label}: {rejection}");
          if (DbScriptTemplate.StepReferences(stages).Count > 0)
            throw new ArgumentException($"{label}: {DbScriptTemplate.FromStepMarker} so vale em passo de escrita.");
          used.UnionWith(DbScriptTemplate.ParametersUsed(stages));
          aggregateSteps.Add(step.Id!);
        }
        else
        {
          var filter = Parse(step.Filter, $"{label}: filtro");
          if (filter is not BsonDocument filterDoc || filterDoc.ElementCount == 0)
            throw new ArgumentException($"{label}: o filtro deve ser um objeto nao vazio. Escrita sem filtro atingiria a colecao inteira.");
          if (AggregationStageGuard.ForbiddenOperatorIn(filterDoc) is { } reason)
            throw new ArgumentException($"{label}: {reason}");
          foreach (var (referenced, _) in DbScriptTemplate.StepReferences(filterDoc))
            if (!aggregateSteps.Contains(referenced))
              throw new ArgumentException($"{label}: {DbScriptTemplate.FromStepMarker} cita '{referenced}', que nao e um passo de agregacao anterior.");
          used.UnionWith(DbScriptTemplate.ParametersUsed(filterDoc));

          if (step.Kind is DbScriptStepKinds.UpdateMany or DbScriptStepKinds.UpdateOne)
          {
            var update = Parse(step.Update, $"{label}: update");
            if (update is not (BsonDocument { ElementCount: > 0 } or BsonArray { Count: > 0 }))
              throw new ArgumentException($"{label}: o update deve ser um objeto ($set, $unset...) ou um pipeline.");
            if (AggregationStageGuard.ForbiddenOperatorIn(update) is { } updateReason)
              throw new ArgumentException($"{label}: {updateReason}");
            used.UnionWith(DbScriptTemplate.ParametersUsed(update));
          }
        }
      }
      catch (ArgumentException ex)
      {
        errors.Add(ex.Message);
      }
    }

    foreach (var missing in used.Where(name => !declared.Contains(name)))
      errors.Add($"O placeholder '{missing}' e usado nos passos mas nao foi declarado nos parametros.");
    if (input.Steps.Count > 0)
      foreach (var unused in declared.Where(name => !used.Contains(name)))
        errors.Add($"O parametro '{unused}' foi declarado mas nao e usado em nenhum passo.");

    var writes = input.Steps.Any(s => DbScriptStepKinds.IsWrite(s.Kind));
    if (writes && !input.Capabilities.Contains(DbScriptCapabilities.Write))
      errors.Add("O script tem passo de escrita: marque a competencia 'write'.");
    if (!writes && input.Capabilities.Contains(DbScriptCapabilities.Write))
      errors.Add("A competencia 'write' exige ao menos um passo de escrita.");
    if (input.IsActive && !writes && !input.Capabilities.Contains(DbScriptCapabilities.Extraction))
      errors.Add("Script de leitura ativo precisa da competencia 'extraction' para gerar o arquivo.");

    return errors;
  }

  private static BsonValue Parse(string? json, string what)
    => string.IsNullOrWhiteSpace(json)
      ? throw new ArgumentException($"{what} obrigatorio.")
      : DbScriptTemplate.Parse(json, what);
}

using System.Text.Json;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;

/// <summary>
/// Extrai os campos estruturados que o agente emite num bloco cercado
/// <c>step-fields</c>, validando contra o contrato declarado no agente.
///
/// Segue o estilo do bloco <c>mcp-tool</c>, mas NAO copia o defeito daquele
/// parser: aqui <c>JsonDocument.Parse</c> fica protegido, porque JSON malformado
/// e um resultado esperado quando quem escreve e um LLM — nao uma excecao.
/// </summary>
public static class StepFieldsParser
{
  /// <summary>Um reparo completa o formato; nao pode trocar valores validos nem promover uma decisao negativa.</summary>
  public static StepFieldsParseResult MergeRepair(StepFieldsParseResult original, StepFieldsParseResult repair,
    IReadOnlyCollection<AgentFieldSpec> contract)
  {
    var pending = InvalidFields(original, contract).Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var fields = repair.Fields.Where(pair => pending.Contains(pair.Key))
      .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    var conflicts = new List<string>();
    var warnings = new List<string>();
    foreach (var pair in original.Fields)
    {
      var spec = contract.FirstOrDefault(s => s.Name.Equals(pair.Key, StringComparison.OrdinalIgnoreCase));
      var declaredEmptyList = spec is { Type: EAgentFieldType.List, EmptyAllowedWhen: not null } && pair.Value.Count == 0;
      if (pending.Contains(pair.Key) && !declaredEmptyList) continue;
      if (repair.Fields.TryGetValue(pair.Key, out var changed) && !changed.SequenceEqual(pair.Value, StringComparer.OrdinalIgnoreCase))
      {
        var message = $"Reparo tentou alterar o valor valido de '{pair.Key}'; a decisao original foi preservada.";
        if (spec is { Type: EAgentFieldType.Text } && spec.AllowedValues is not { Count: > 0 }) warnings.Add(message);
        else conflicts.Add(message);
      }
      fields[pair.Key] = pair.Value;
    }
    foreach (var name in repair.Fields.Keys.Where(name => !pending.Contains(name) && !original.Fields.ContainsKey(name)))
      warnings.Add($"Campo '{name}' nao solicitado no reparo foi ignorado.");
    Validate(fields, contract, conflicts);
    conflicts.AddRange(repair.Violations.Where(v => !conflicts.Contains(v)));
    return new StepFieldsParseResult(fields, conflicts, warnings);
  }

  private const string BlockPattern = "```step-fields\\s*(.*?)```";

  /// <summary>
  /// Extrai e valida os campos. Contrato vazio devolve
  /// <see cref="StepFieldsParseResult.Empty"/> sem olhar a saida — agente sem
  /// contrato declarado continua funcionando exatamente como antes.
  /// </summary>
  public static StepFieldsParseResult Parse(string? output, IReadOnlyCollection<AgentFieldSpec> contract)
    => ParseCore(output, contract, validate: true);

  /// <summary>O reparo pode emitir somente os campos pendentes; o contrato completo e validado apos a fusao.</summary>
  public static StepFieldsParseResult ParsePatch(string? output, IReadOnlyCollection<AgentFieldSpec> contract)
    => ParseCore(output, contract, validate: false);

  public static IReadOnlyList<AgentFieldSpec> InvalidFields(StepFieldsParseResult result, IReadOnlyCollection<AgentFieldSpec> contract)
  {
    var invalid = contract.Where(spec =>
    {
      var violations = new List<string>();
      Validate(result.Fields, [spec], violations);
      return violations.Count > 0;
    }).ToList();
    foreach (var condition in invalid.Select(s => s.EmptyAllowedWhen).OfType<AgentFieldEmptyCondition>().ToList())
    {
      if (string.IsNullOrWhiteSpace(condition.EvidenceField)) continue;
      var evidenceSpec = contract.FirstOrDefault(s => s.Name.Equals(condition.EvidenceField, StringComparison.OrdinalIgnoreCase));
      if (evidenceSpec is not null && !invalid.Contains(evidenceSpec)
        && (!result.Fields.TryGetValue(evidenceSpec.Name, out var evidence) || !evidence.Any(e => !string.IsNullOrWhiteSpace(e))))
        invalid.Add(evidenceSpec);
    }
    return invalid;
  }

  private static StepFieldsParseResult ParseCore(string? output, IReadOnlyCollection<AgentFieldSpec> contract, bool validate)
  {
    if (contract is null || contract.Count == 0)
      return StepFieldsParseResult.Empty;

    var violations = new List<string>();
    var raw = ExtractBlock(output, violations);
    var fields = raw is null
      ? new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
      : ReadObject(raw, violations);

    if (validate) Validate(fields, contract, violations);

    return new StepFieldsParseResult(fields, violations);
  }

  /// <summary>Ultimo bloco vence: se o agente se corrigir ao longo da resposta,
  /// a ultima emissao e a que vale.</summary>
  private static string? ExtractBlock(string? output, List<string> violations)
  {
    if (string.IsNullOrWhiteSpace(output))
    {
      violations.Add("Saida vazia: bloco step-fields ausente.");
      return null;
    }

    var matches = Regex.Matches(
      output, BlockPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

    if (matches.Count == 0)
    {
      violations.Add("Bloco step-fields ausente na saida do agente.");
      return null;
    }

    var json = matches[^1].Groups[1].Value.Trim();
    if (string.IsNullOrWhiteSpace(json))
    {
      violations.Add("Bloco step-fields vazio.");
      return null;
    }

    return json;
  }

  private static Dictionary<string, IReadOnlyList<string>> ReadObject(string json, List<string> violations)
  {
    var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    JsonDocument document;
    try
    {
      document = JsonDocument.Parse(json);
    }
    catch (JsonException exception)
    {
      violations.Add($"Bloco step-fields nao e JSON valido: {exception.Message}");
      return fields;
    }

    using (document)
    {
      if (document.RootElement.ValueKind != JsonValueKind.Object)
      {
        violations.Add("Bloco step-fields precisa conter um objeto JSON.");
        return fields;
      }

      foreach (var property in document.RootElement.EnumerateObject())
      {
        var values = ReadValues(property.Value);
        if (values is null)
        {
          violations.Add($"Campo '{property.Name}' tem valor de tipo nao suportado.");
          continue;
        }

        fields[property.Name.Trim()] = values;
      }
    }

    return fields;
  }

  /// <summary>Escalar vira lista de um elemento; array vira lista. Normalizacao
  /// unica para que a rota avalie igualdade e continencia do mesmo jeito.</summary>
  private static IReadOnlyList<string>? ReadValues(JsonElement element)
  {
    switch (element.ValueKind)
    {
      case JsonValueKind.String:
      case JsonValueKind.Number:
      case JsonValueKind.True:
      case JsonValueKind.False:
        return new[] { Scalar(element) };

      case JsonValueKind.Null:
        return Array.Empty<string>();

      case JsonValueKind.Array:
        var values = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
          if (item.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
            return null;
          if (item.ValueKind != JsonValueKind.Null)
            values.Add(Scalar(item));
        }
        return values;

      default:
        return null;
    }
  }

  private static string Scalar(JsonElement element) => element.ValueKind switch
  {
    JsonValueKind.String => element.GetString() ?? string.Empty,
    JsonValueKind.True => "true",
    JsonValueKind.False => "false",
    _ => element.ToString()
  };

  private static void Validate(
    IReadOnlyDictionary<string, IReadOnlyList<string>> fields,
    IReadOnlyCollection<AgentFieldSpec> contract,
    List<string> violations)
  {
    foreach (var spec in contract)
    {
      var present = fields.TryGetValue(spec.Name, out var values);
      if (!present || values!.Count == 0 || values.All(string.IsNullOrWhiteSpace))
      {
        var allowedEmpty = present && values!.Count == 0 && spec.Type == EAgentFieldType.List
          && spec.EmptyAllowedWhen is { } condition
          && !string.IsNullOrWhiteSpace(condition.Field) && !string.IsNullOrWhiteSpace(condition.Value)
          && !string.IsNullOrWhiteSpace(condition.EvidenceField)
          && fields.TryGetValue(condition.Field, out var status) && status.Count == 1
          && string.Equals(status[0]?.Trim(), condition.Value, StringComparison.OrdinalIgnoreCase)
          && fields.TryGetValue(condition.EvidenceField, out var evidence) && evidence.Any(e => !string.IsNullOrWhiteSpace(e));
        if (spec.Required && !allowedEmpty)
          violations.Add($"Campo obrigatorio '{spec.Name}' ausente ou vazio.");
        continue;
      }

      if (spec.Type == EAgentFieldType.Text && values.Count > 1)
        violations.Add($"Campo '{spec.Name}' aceita um unico valor, veio {values.Count}.");

      if (spec.AllowedValues is null || spec.AllowedValues.Count == 0)
        continue;

      foreach (var value in values)
      {
        if (!spec.AllowedValues.Contains(value, StringComparer.OrdinalIgnoreCase))
          violations.Add(
            $"Campo '{spec.Name}' recebeu '{value}', fora dos valores aceitos ({string.Join(", ", spec.AllowedValues)}).");
      }
    }
  }
}

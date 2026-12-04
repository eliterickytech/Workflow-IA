namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Regra pura da validacao de completude do pacote SDD (porta do
/// <c>sdd_completeness.py</c>): existencia, tamanho minimo, ISSUE no cabecalho,
/// secoes obrigatorias por template e placeholders nao preenchidos.
/// </summary>
public static class SddCompletenessRule
{
  public static readonly (string Doc, string[] Sections)[] TechnicalDocs =
  [
    ("tecnico.md", ["Objetivo e escopo", "Onde alterar", "Tarefas", "Testes"]),
  ];
  /// <summary>
  /// Secoes exigidas por documento. A FONTE DA VERDADE sao os templates em
  /// <c>.ai/_shared/templates/sdd/</c> — e o contrato que os agentes seguem e que vive
  /// versionado; o hook so confere se foi cumprido.
  ///
  /// <para>Ate a RIC-254 quatro entradas cobravam secao que nenhum template define
  /// (<c>plan.md</c> "Visao Geral", <c>tasks.md</c> "Checklist de Execucao" e "Gates",
  /// <c>progress.md</c> "Estado"), entao um SDD que seguia o template a risca REPROVAVA.
  /// Ao mexer aqui, confira o template antes — nao o contrario.</para>
  ///
  /// <para>O casamento e por PREFIXO do titulo (ver <see cref="MarkdownSectionParser.HasSection"/>),
  /// entao "Arquitetura" casa "## 2. Arquitetura Proposta" e "Historico" casa
  /// "## Historico de Revisoes".</para>
  /// </summary>
  public static readonly (string Doc, string[] Sections)[] ExpectedDocs =
  [
    ("spec.md", ["Resumo Executivo", "Contexto", "Problema", "Objetivo", "Escopo",
      "Requisitos Funcionais", "Requisitos Nao Funcionais"]),
    ("plan.md", ["Resumo Tecnico", "Arquitetura", "Decisoes"]),
    ("tasks.md", ["Tarefas", "Definition Of Done"]),
    ("progress.md", ["Status das Tarefas", "Historico"]),
  ];

  private static readonly string[] Placeholders =
    ["<ISSUE>", "<Titulo>", "<AGENTE>", "<SPRINT>", "<DD/MM/AAAA>",
     "<requisito>", "<criterio>", "<path>", "<repo>", "<tarefa objetiva>"];

  private static readonly string[] Critical = ["<ISSUE>", "<Titulo>"];

  public sealed record DocFinding(
    string Doc,
    string Status,
    IReadOnlyList<string> Messages,
    int SectionsFound,
    int SectionsTotal,
    bool SectionsEvaluated);

  public static DocFinding CheckDoc(string doc, string? content, string issue, IReadOnlyList<string> sections)
  {
    if (content is null)
      return new DocFinding(doc, "fail", [$"arquivo nao existe"], 0, sections.Count, false);

    if (content.Trim().Length < 200)
      return new DocFinding(doc, "fail",
        [$"conteudo muito curto ({content.Trim().Length} chars); provavelmente nao foi preenchido"],
        0, sections.Count, false);

    var messages = new List<string>();
    var status = "ok";

    var head = content.Length <= 500 ? content : content[..500];
    if (!head.Contains(issue, StringComparison.Ordinal))
    {
      status = "fail";
      messages.Add($"cabecalho nao menciona ISSUE {issue}");
    }

    var found = 0;
    var missing = new List<string>();
    foreach (var section in sections)
    {
      if (MarkdownSectionParser.HasSection(content, section)) found++;
      else missing.Add(section);
    }
    if (missing.Count > 0)
    {
      status = "fail";
      messages.Add($"secoes obrigatorias ausentes: {string.Join(", ", missing)}");
    }

    var phFound = Placeholders.Where(p => content.Contains(p, StringComparison.Ordinal)).ToList();
    if (phFound.Count > 0)
    {
      var crit = phFound.Where(Critical.Contains).ToList();
      if (crit.Count > 0)
      {
        status = "fail";
        messages.Add($"placeholders criticos nao preenchidos: {string.Join(", ", crit)}");
      }
      else if (status == "ok")
      {
        status = "warn";
        messages.Add($"alguns placeholders ainda presentes (pode ser exemplo): {string.Join(", ", phFound.Take(3))}...");
      }
    }

    if (status == "ok" && messages.Count == 0) messages.Add("OK");
    return new DocFinding(doc, status, messages, found, sections.Count, true);
  }
}

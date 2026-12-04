using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;

/// <summary>
/// Refinamento de ISSUE (Spec Assistant) na collection `spec_refinements` —
/// collection APARTADA de `activities` (decisao 2026-07-08): o refinamento
/// nasce antes da atividade existir, tem ciclo de vida proprio (draft ->
/// published vN) e carrega a CONVERSA inteira (retomar sessao). A atividade,
/// quando nascer, e referenciada por <see cref="ActivityId"/>.
/// </summary>
public class SpecRefinement
{
  public Guid Id { get; set; } = Guid.NewGuid();

  /// <summary>Isolamento multi-projeto. Null enquanto nao vinculado.</summary>
  public Guid? ProjectId { get; set; }

  /// <summary>FK -> `squads._id` (BinData CSUUID). Equipe dona do refinamento, definida
  /// no nascimento a partir do membership do autor (RIC-235) — e o que permite a tela
  /// mostrar o trabalho da EQUIPE, e nao so as sessoes de quem esta logado.
  ///
  /// <para>Null em documento anterior a M227 cujo autor nao tinha squad, e em refinamento
  /// criado por usuario sem equipe. Documento sem squad e invisivel a quem tem corte de
  /// visao ativo, pela mesma regra que ja vale para <c>Activity.SquadId</c>.</para></summary>
  public Guid? SquadId { get; set; }

  /// <summary>Chave no tracker (ex.: DRHOPERACAO-230). Null = especificacao do zero.</summary>
  public string? IssueKey { get; set; }

  public ESpecRefinementMode Mode { get; set; }
  public ESpecRefinementStatus Status { get; set; } = ESpecRefinementStatus.Draft;

  /// <summary>Certeza da IA (0-100) no ultimo turno.</summary>
  public int Certainty { get; set; }
  public bool Ready { get; set; }

  /// <summary>A entrevista inteira — permite retomar a sessao de onde parou.</summary>
  public List<SpecMessage> Conversation { get; set; } = new();

  /// <summary>Artefato corrente (modo negocio: o documento; modo tecnico: o
  /// pacote bruto com os marcadores &lt;!-- arquivo: X --&gt;).</summary>
  public string Artifact { get; set; } = string.Empty;

  /// <summary>Pacote SDD separado por documento (modo tecnico). Null no negocio.</summary>
  public SpecDocuments? Documents { get; set; }

  /// <summary>Ultima versao PUBLICADA (0.0.0 = nunca publicada).
  /// Regra: publish comum incrementa minor; publish com certeza 100 (PRONTO)
  /// incrementa major e zera minor; patch reservado p/ correcao manual.</summary>
  public SpecVersion Version { get; set; } = new();

  public List<SpecPublication> Publications { get; set; } = new();

  /// <summary>Hash (SHA-256 hex) da descricao COMPLETA que NOS gravamos no
  /// tracker por ultimo (negocio + tecnico compostos) — detecta edicao externa
  /// (conflito draft x Jira).</summary>
  public string? TrackerDescriptionHash { get; set; }
  public DateTime? TrackerSyncedAt { get; set; }

  /// <summary>A SECAO deste modo em wiki markup, como publicada por ultimo.
  /// A descricao no Jira e a composicao Negocio + Tecnico: ao publicar um modo,
  /// a secao do outro e reaproveitada daqui (nunca um substitui o outro).
  /// No modo tecnico e o INDICE (os documentos completos vao em comentarios).</summary>
  public string? TrackerDescription { get; set; }

  /// <summary>Modo tecnico: id do comentario do Jira por documento
  /// (spec/plan/tasks/progress). Republicar ATUALIZA os mesmos comentarios.</summary>
  public Dictionary<string, string>? TrackerCommentIds { get; set; }

  /// <summary>
  /// Sessao de conversa da CLI que sustenta este refinamento. O UUID e gerado por NOS e
  /// informado a CLI (<c>--session-id</c>), entao a partir do segundo turno so a fala nova
  /// da PO precisa ser enviada — antes o prompt inteiro era remontado a cada turno e
  /// estourava o limite da linha de comando (RIC-173).
  ///
  /// Null quando a CLI em uso nao suporta continuidade (codex, gemini) ou o refinamento
  /// ainda nao teve turno algum.
  /// </summary>
  public Guid? CliSessionId { get; set; }

  /// <summary>
  /// CLI dona de <see cref="CliSessionId"/>. O id so vale dentro da propria ferramenta:
  /// trocar o provider default invalida a sessao e o proximo turno recomeca do zero.
  /// </summary>
  public string? CliTool { get; set; }

  /// <summary>
  /// Hash do artefato que a sessao da CLI conhece. Divergiu (a PO editou o SDD na tela),
  /// o artefato volta a ser enviado no turno; igual, ele fica de fora — e a maior parte
  /// do prompt.
  /// </summary>
  public string? CliArtifactHash { get; set; }

  /// <summary>Atividade do orquestrador, quando nascer.</summary>
  public Guid? ActivityId { get; set; }

  public bool IsActive { get; set; } = true;
  public Guid CreatedBy { get; set; }
  public Guid? UpdatedBy { get; set; }
  public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
  public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class SpecMessage
{
  /// <summary>po | assistant.</summary>
  public string Role { get; set; } = default!;
  public string Content { get; set; } = default!;
  public DateTime At { get; set; } = DateTime.UtcNow;
}

/// <summary>Pacote SDD do modo tecnico, um campo por documento.</summary>
/// <summary>
/// Documentos separados do artefato do refinamento. O modo tecnico preenche o quarteto
/// SDD; o de negocio preenche os dois de requisito (RIC-233).
///
/// Os nomes casam com o conjunto canonico de `docs/guias/artefatos-de-atividade.md` — e
/// e por eles que a familia `activity-outputs` materializa os arquivos em
/// `data/{slug}/out/{ISSUE}/`.
/// </summary>
public class SpecDocuments
{
  public string? Technical { get; set; }
  public string? Spec { get; set; }
  public string? Plan { get; set; }
  public string? Tasks { get; set; }
  public string? Progress { get; set; }

  /// <summary>Cenarios em Given/When/Then, do refinamento de negocio.</summary>
  public string? RequirementsBdd { get; set; }

  /// <summary>Criterios de aceite, do refinamento de negocio.</summary>
  public string? AcceptanceCriteria { get; set; }

  /// <summary>
  /// Documentos preenchidos, com o nome de arquivo canonico (sem extensao). Vazio
  /// quando o refinamento nao produziu nenhum.
  /// </summary>
  public IReadOnlyDictionary<string, string> AsMap()
  {
    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    if (!string.IsNullOrWhiteSpace(Technical))
      Add(map, "tecnico", Technical);
    else
    {
      Add(map, "spec", Spec);
      Add(map, "plan", Plan);
      Add(map, "tasks", Tasks);
      Add(map, "progress", Progress);
    }
    Add(map, "requirements-bdd", RequirementsBdd);
    Add(map, "acceptance-criteria", AcceptanceCriteria);
    return map;
  }

  private static void Add(IDictionary<string, string> map, string name, string? content)
  {
    if (!string.IsNullOrWhiteSpace(content))
      map[name] = content;
  }
}

public class SpecVersion
{
  public int Major { get; set; }
  public int Minor { get; set; }
  public int Patch { get; set; }

  public override string ToString() => $"{Major}.{Minor}.{Patch}";
}

public class SpecPublication
{
  public SpecVersion Version { get; set; } = new();
  public DateTime PublishedAt { get; set; } = DateTime.UtcNow;
  public Guid PublishedBy { get; set; }

  /// <summary>Nome de exibicao de quem publicou (denormalizado p/ o
  /// Historico de Revisoes nao precisar resolver usuario a cada render).</summary>
  public string? PublishedByName { get; set; }

  public int Certainty { get; set; }
  public int PendingCount { get; set; }
  public string? TrackerUrl { get; set; }
}

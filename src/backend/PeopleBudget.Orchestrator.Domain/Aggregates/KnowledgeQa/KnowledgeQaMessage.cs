using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;

/// <summary>
/// Uma troca do "Pergunte para IA": a pergunta e a resposta que ela produziu
/// (RIC-229). Persistida em `knowledge_qa_messages`.
///
/// O historico e POR USUARIO e por projeto: cada um ve so o que perguntou. A
/// conversa nao e compartilhada — ela costuma conter recorte de dado do produto, e
/// tratar isso como conteudo publico seria vazamento por descuido.
///
/// Guarda tambem as CONSULTAS executadas no modo `Base de dados`. Sem elas o
/// historico traria um numero sem como conferir de onde veio, que e justamente o
/// que o "Veja a consulta" existe para evitar.
/// </summary>
public class KnowledgeQaMessage : AggregateRoot<KnowledgeQaMessageId>
{
  /// <summary>FK para `users._id` — o autor. Ninguem le a pergunta de outro.</summary>
  public Guid UserId { get; private set; }

  /// <summary>Projeto ativo no momento da pergunta. Nulo quando nao havia.</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>Modo usado: `direct`, `details`, `guide`, `database` ou `compare`.</summary>
  public string Mode { get; private set; } = default!;

  public string Question { get; private set; } = default!;

  public string? Answer { get; private set; }

  /// <summary>Falso quando nao houve resposta — sem contexto no RAG, ou o agente
  /// devolveu perguntas em vez de consultar.</summary>
  public bool HasAnswer { get; private set; }

  /// <summary>Consultas executadas, so no modo `Base de dados`.</summary>
  public IReadOnlyCollection<KnowledgeQaQuery> Queries => _queries.AsReadOnly();

  /// <summary>Colecao NAO pode ser readonly: o driver do Mongo nao desserializa.</summary>
  private List<KnowledgeQaQuery> _queries = [];

  /// <summary>
  /// Rota do modo `Base de dados`: `Query`, `Script` ou `Extraction`. Nulo nas trocas
  /// anteriores a RIC-229 e nos demais modos.
  /// </summary>
  public string? Kind { get; private set; }

  /// <summary>
  /// Script `mongosh` entregue, INTEIRO. Guardar a referencia em vez do conteudo
  /// obrigaria o usuario a refazer a pergunta para copiar o script de novo — e refazer
  /// a pergunta pode devolver outro script, ja que a base mudou desde entao.
  /// </summary>
  public string? Script { get; private set; }

  /// <summary>Duracao da geracao. E o dado que responde "por que demorou tanto?" —
  /// uma pergunta que le codigo-fonte passa de 100 segundos.</summary>
  public int ElapsedMs { get; private set; }

  public DateTime CreatedAt { get; private set; }

  /// <summary>
  /// Comparativo Vetorial x BM25, so no modo `compare`. Guarda as duas respostas inteiras
  /// e o voto: o historico reabre o comparativo sem refazer a busca, que hoje poderia
  /// devolver outro ranking.
  /// </summary>
  public KnowledgeQaComparison? Comparison { get; private set; }
  public string? GenerationChannel { get; private set; }

  private KnowledgeQaMessage() { }

  public static KnowledgeQaMessage Create(
    Guid userId,
    Guid? projectId,
    string mode,
    string question,
    string? answer,
    bool hasAnswer,
    IEnumerable<KnowledgeQaQuery>? queries = null,
    int elapsedMs = 0,
    string? kind = null,
    string? script = null,
    KnowledgeQaComparison? comparison = null,
    string? generationChannel = null)
  {
    return new KnowledgeQaMessage
    {
      Id = KnowledgeQaMessageId.CreateNew(),
      UserId = userId,
      ProjectId = projectId,
      Mode = (mode ?? string.Empty).Trim().ToLowerInvariant(),
      Question = (question ?? string.Empty).Trim(),
      Answer = answer,
      HasAnswer = hasAnswer,
      _queries = queries?.ToList() ?? [],
      ElapsedMs = elapsedMs < 0 ? 0 : elapsedMs,
      Kind = string.IsNullOrWhiteSpace(kind) ? null : kind.Trim(),
      Script = string.IsNullOrWhiteSpace(script) ? null : script,
      Comparison = comparison,
      GenerationChannel = generationChannel,
      CreatedAt = DateTime.UtcNow,
    };
  }

  /// <summary>Confere a posse antes de deixar apagar. Sem isso, um id vazado
  /// apagaria a conversa de outra pessoa.</summary>
  public bool BelongsTo(Guid userId) => UserId == userId;
}

/// <summary>Consulta executada no banco do produto, guardada junto da resposta.</summary>
public class KnowledgeQaQuery
{
  public string Database { get; private set; } = default!;
  public string Collection { get; private set; } = default!;
  public string Operation { get; private set; } = default!;
  public string? FilterJson { get; private set; }
  public string? ProjectionJson { get; private set; }
  public string? SortJson { get; private set; }
  public int? Limit { get; private set; }
  public string MongoShell { get; private set; } = default!;
  public string Outcome { get; private set; } = default!;

  /// <summary>Mapa coluna -&gt; (valor -&gt; rotulo) aplicado na resposta. Guardado
  /// junto para o historico reproduzir a mesma tabela do momento da pergunta.</summary>
  public Dictionary<string, Dictionary<string, string>>? Translations { get; private set; }

  private KnowledgeQaQuery() { }

  public static KnowledgeQaQuery Create(
    string database,
    string collection,
    string operation,
    string? filterJson,
    string mongoShell,
    string outcome,
    string? projectionJson = null,
    string? sortJson = null,
    int? limit = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? translations = null)
  {
    return new KnowledgeQaQuery
    {
      Database = database,
      Collection = collection,
      Operation = operation,
      FilterJson = filterJson,
      ProjectionJson = projectionJson,
      SortJson = sortJson,
      Limit = limit,
      MongoShell = mongoShell,
      Outcome = outcome,
      Translations = translations?.ToDictionary(
        entry => entry.Key,
        entry => entry.Value.ToDictionary(v => v.Key, v => v.Value)),
    };
  }
}

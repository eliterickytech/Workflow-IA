using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

public sealed class MongoReviewMcpToolSet(IMongoReviewService reviews,
  IMongoSpecialistJobs? jobs = null) : INativeMcpToolSet
{
  private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new("mongo_review_require", "Backend: registra as entregas da execucao como pendentes de revisao MongoDB. Chamar ao iniciar a atividade; sem repositories usa os repositorios da execucao.",
      """{"type":"object","properties":{"executionId":{"type":"string"},"repositories":{"type":"string","description":"Nomes cadastrados separados por virgula"}},"required":["executionId"]}"""),
    new("mongo_review_request", "Enfileira o especialista MongoDB e retorna imediatamente. Consulte mongo_review_status com executionId ate encerrar. Nao edite consultas nem faca commit enquanto aguarda a linha de base/parecer. O alvo DEV e o banco base sao resolvidos no cadastro do projeto.",
      """{"type":"object","properties":{"executionId":{"type":"string"},"task":{"type":"string"}},"required":["executionId","task"]}"""),
    new("mongo_review_status", "Consulta fase e resultado sem disparar nova chamada. Espera ate 20s por padrao quando ativo (waitSeconds: 0..30), evitando voltas repetidas do modelo. failed: veja fase e requestId. completed significa chamada encerrada: confira mongo_review_check antes do commit.",
      """{"type":"object","properties":{"executionId":{"type":"string"},"waitSeconds":{"type":"integer","minimum":0,"maximum":30}},"required":["executionId"]}"""),
    new("mongo_review_begin", "Abre revisao MongoDB da execucao/repositorio e captura a identidade do index Git. Preparar os arquivos da entrega antes de chamar.",
      """{"type":"object","properties":{"executionId":{"type":"string"},"repository":{"type":"string"},"runId":{"type":"string","description":"MongoReviewRunId fornecido pelo runtime na tarefa delegada"}},"required":["executionId","repository"]}"""),
    new("mongo_review_submit", "Registra parecer e recomendacoes. changeStatus: recommended, applied, unchanged ou blocked; recommended e applied exigem recommendation. Para cada consulta com sugestao preencha problem (o que esta ruim, com os numeros do explain: estagio, docs examinados x retornados), recommendation (o que mudar: indice, filtro, projecao, ordenacao) e rationale (por que: ganho esperado ou medido). Percentuais exigem applied e capturas comparaveis; informar tempos ou ganhos nao produz evidencia. A chamada efetiva do especialista e confirmada pelo runtime.",
      """{"type":"object","properties":{"reviewId":{"type":"string"},"reportJson":{"type":"string","description":"JSON: status completed|no-impact|blocked, summary, recommendation, queries [{name,collection,queryShape (JSON),summary,problem? (o que esta ruim, com numeros do explain; ex.: COLLSCAN em Employee filtrando por companyGroupId sem indice, 120000 docs examinados para 300 retornados),recommendation (o que mudar; obrigatoria em recommended/applied),rationale? (por que fazer: menos documentos lidos, troca de estagio, latencia; ganho esperado ou medido),changeStatus,beforeCaptureId?,afterCaptureId?}]"}},"required":["reviewId","reportJson"]}"""),
    new("mongo_review_capture", "Captura 7 a 21 amostras de uma leitura limitada em DEV, apos duas execucoes de aquecimento, e o explain executionStats da mesma leitura (docs e keys examinados, nReturned, estagio e indice). Capture a linha de base ANTES de alterar e o depois com o mesmo cenario. Grava somente tempos, trabalho do plano, estrutura sanitizada e hash do resultado. Nao e latencia da aplicacao; nao executar em producao.",
      """{"type":"object","properties":{"reviewId":{"type":"string"},"requestJson":{"type":"string","description":"JSON: queryName,environment=dev,tenant,collection,scenario (identificador do mesmo cenario antes/depois),filterJson?,projectionJson?,sortJson?,pipelineJson? (com $limit terminal igual a limit),limit (1..200),samples (7..21)"}},"required":["reviewId","requestJson"]}"""),
    new("mongo_review_check", "Valida obrigatoriamente antes do commit o parecer MongoDB da revisao Git atual. Bloqueia parecer ausente, especialista nao chamado, falha ou index modificado.",
      """{"type":"object","properties":{"executionId":{"type":"string"},"repository":{"type":"string"}},"required":["executionId","repository"]}"""),
    new("mongo_review_detail", "Consulta parecer, capturas e historico da revisao respeitando projeto e equipe.",
      """{"type":"object","properties":{"reviewId":{"type":"string"}},"required":["reviewId"]}""")
  ];
  public IReadOnlyList<NativeMcpTool> Tools => Catalog;
  public bool Handles(string name) => Catalog.Any(t => t.Name == name);
  public async Task<string> InvokeAsync(string name, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    Guid Id(string key) => Guid.Parse(NativeMcpArguments.Required(arguments, key));
    object result;
    switch (name)
    {
      case "mongo_review_require":
        await reviews.RequireAsync(Id("executionId"), (NativeMcpArguments.Optional(arguments, "repositories") ?? string.Empty)
          .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), ct);
        result = new { status = "pending" }; break;
      case "mongo_review_request":
        if (jobs is null) throw new InvalidOperationException("Fila do especialista indisponivel.");
        result = JobResult(await jobs.RequestAsync(Id("executionId"), NativeMcpArguments.Required(arguments, "task"), ct)); break;
      case "mongo_review_status":
        if (jobs is null) throw new InvalidOperationException("Fila do especialista indisponivel.");
        var status = await jobs.StatusAsync(Id("executionId"), ct);
        var waitSeconds = Math.Clamp(NativeMcpArguments.OptionalInt(arguments, "waitSeconds", 20), 0, 30);
        if (waitSeconds > 0 && status?.Status is "queued" or "running")
        {
          await Task.Delay(TimeSpan.FromSeconds(waitSeconds), ct);
          status = await jobs.StatusAsync(Id("executionId"), ct);
        }
        result = status is null ? new { status = "not-found" } : JobResult(status); break;
      case "mongo_review_begin":
        result = await reviews.BeginAsync(Id("executionId"), NativeMcpArguments.Required(arguments, "repository"), ct,
          Guid.TryParse(NativeMcpArguments.Optional(arguments, "runId"), out var run) ? run : null); break;
      case "mongo_review_submit":
        result = await reviews.SubmitAsync(Id("reviewId"), JsonSerializer.Deserialize<MongoReviewSubmission>(
          NativeMcpArguments.Required(arguments, "reportJson"), Json) ?? throw new ArgumentException("Parecer JSON invalido."), ct); break;
      case "mongo_review_capture":
        result = await reviews.CaptureAsync(Id("reviewId"), JsonSerializer.Deserialize<MongoCaptureRequest>(
          NativeMcpArguments.Required(arguments, "requestJson"), Json) ?? throw new ArgumentException("Captura JSON invalida."), ct); break;
      case "mongo_review_check":
        var repository = NativeMcpArguments.Required(arguments, "repository");
        result = await reviews.CheckAsync(Id("executionId"), repository, string.Empty, ct); break;
      case "mongo_review_detail": result = await reviews.DetailAsync(Id("reviewId"), ct); break;
      default: throw new ArgumentException("Tool de revisao desconhecida.");
    }
    return JsonSerializer.Serialize(result, Json);
  }

  private static object JobResult(MongoSpecialistJob job) => new
  {
    job.ExecutionId, job.RequestId, job.Status, job.Phase, job.Machine,
    job.CreatedAt, job.StartedAt, job.FinishedAt, job.Output, job.Error
  };
}

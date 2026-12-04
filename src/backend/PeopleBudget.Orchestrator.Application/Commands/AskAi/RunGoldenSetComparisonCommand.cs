using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Commands.AskAi;

/// <summary>Roda o comparativo Vetorial x BM25 no conjunto de referencia e grava a rodada.</summary>
/// <param name="TopK">Trechos por metodo, o mesmo nos dois lados.</param>
public record RunGoldenSetComparisonCommand(int TopK = 10) : IRequest<RetrievalEvalComparison>;

public class RunGoldenSetComparisonCommandHandler(IRagRetrievalComparisonEvaluator evaluator)
  : IRequestHandler<RunGoldenSetComparisonCommand, RetrievalEvalComparison>
{
  public Task<RetrievalEvalComparison> Handle(RunGoldenSetComparisonCommand command, CancellationToken ct)
    => evaluator.RunAsync(command.TopK, ct);
}

/// <summary>Ultima rodada do comparativo no conjunto de referencia, ou nulo.</summary>
public record GetLatestGoldenSetComparisonQuery : IRequest<RetrievalEvalComparison?>;

public class GetLatestGoldenSetComparisonQueryHandler(IRagRetrievalComparisonEvaluator evaluator)
  : IRequestHandler<GetLatestGoldenSetComparisonQuery, RetrievalEvalComparison?>
{
  public Task<RetrievalEvalComparison?> Handle(GetLatestGoldenSetComparisonQuery query, CancellationToken ct)
    => evaluator.GetLatestAsync(ct);
}

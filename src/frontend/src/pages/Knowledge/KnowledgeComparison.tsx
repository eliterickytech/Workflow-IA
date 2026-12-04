import { PoButton } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { Pill } from "../../components/widgets/Widgets";
import type {
  KnowledgeComparisonDto,
  KnowledgeComparisonScoreDto,
  KnowledgeComparisonSideDto,
  KnowledgeComparisonStatus,
  KnowledgeComparisonSummaryDto,
  KnowledgeComparisonWinner,
  RetrievalEvalComparison,
  RetrievalEvalMethodSummary,
} from "../../types/api";

const METHOD_LABEL: Record<
  KnowledgeComparisonSideDto["method"],
  { label: string; icon: string }
> = {
  vector: { label: "Vetorial", icon: "fa-vector-square" },
  bm25: { label: "BM25", icon: "fa-font" },
};

const STATUS_META: Record<
  KnowledgeComparisonStatus,
  { label: string; color: string }
> = {
  ok: { label: "ok", color: "var(--st-done)" },
  "sem-resultado": { label: "sem resultado", color: "var(--st-retry)" },
  indisponivel: { label: "indisponível", color: "var(--st-failed)" },
};

const VOTES: { id: KnowledgeComparisonWinner; label: string; icon: string }[] =
  [
    { id: "vector", label: "Vetorial", icon: "fa-vector-square" },
    { id: "bm25", label: "BM25", icon: "fa-font" },
    { id: "tie", label: "Empate", icon: "fa-equals" },
    { id: "none", label: "Nenhum", icon: "fa-ban" },
  ];

/** Milissegundos curtos em ms; a partir de 1s, segundos com uma casa. */
function formatMs(ms?: number | null): string {
  if (ms === undefined || ms === null) return "—";
  return ms < 1000 ? `${Math.round(ms)} ms` : `${(ms / 1000).toFixed(1)} s`;
}

function ComparisonColumn({
  side,
  renderAnswer,
}: {
  side: KnowledgeComparisonSideDto;
  renderAnswer: (answer: string, hasStructuredSources: boolean) => string;
}) {
  const method = METHOD_LABEL[side.method];
  const status = STATUS_META[side.status] ?? STATUS_META.indisponivel;

  return (
    <div className="kqa-cmp-col" data-testid={`kqa-cmp-${side.method}`}>
      <div className="kqa-cmp-head">
        <span className="kqa-cmp-title">
          <i className={`fa-solid ${method.icon}`}></i> {method.label}
        </span>
        <Pill color={status.color} soft>
          {status.label}
        </Pill>
        <span
          className="kqa-elapsed"
          title="Tempo da busca (no vetorial inclui o embedding da pergunta)"
        >
          <i className="fa-regular fa-clock"></i> {formatMs(side.elapsedMs)}
        </span>
      </div>

      {side.answer ? (
        <div
          className="kqa-answer"
          dangerouslySetInnerHTML={{
            __html: renderAnswer(side.answer, side.sources.length > 0),
          }}
        />
      ) : (
        <div className="kqa-cmp-reason">
          <i className="fa-solid fa-circle-info"></i>{" "}
          {side.reason ?? "Sem resposta para este método."}
        </div>
      )}

      {side.sources.length > 0 && (
        <div className="kqa-sources">
          <span className="kqa-sources-label">
            <i className="fa-solid fa-book"></i> Fontes
          </span>
          {side.sources.map((s, i) => (
            <span key={i} className="kqa-source" title={s.snippet}>
              [{i + 1}] {s.title}{" "}
              <b className="kqa-cmp-score">{s.score.toFixed(3)}</b>
            </span>
          ))}
        </div>
      )}
    </div>
  );
}

/**
 * Comparativo Vetorial x BM25 de uma pergunta: as duas respostas lado a lado (empilham no
 * celular), a faixa de sobreposição das fontes e o "Qual respondeu melhor?".
 */
export function KnowledgeComparisonView({
  comparison,
  vote,
  canVote,
  voting,
  onVote,
  renderAnswer,
}: {
  comparison: KnowledgeComparisonDto;
  vote?: KnowledgeComparisonWinner | null;
  canVote: boolean;
  voting: boolean;
  onVote: (winner: KnowledgeComparisonWinner) => void;
  renderAnswer: (answer: string, hasStructuredSources: boolean) => string;
}) {
  const m = comparison.metrics;

  return (
    <div className="kqa-bubble kqa-cmp">
      <div className="kqa-cmp-grid">
        <ComparisonColumn
          side={comparison.vector}
          renderAnswer={renderAnswer}
        />
        <ComparisonColumn side={comparison.bm25} renderAnswer={renderAnswer} />
      </div>

      <div className="kqa-cmp-metrics">
        <span>
          <i className="fa-solid fa-copy" aria-hidden="true" />{" "}
          <b>{m.commonSources}</b> fonte(s) em comum
        </span>
        <span>
          <i className="fa-solid fa-object-group" aria-hidden="true" />{" "}
          Jaccard <b>{m.jaccard.toFixed(2)}</b>
        </span>
        <span title="Posição da fonte top do Vetorial no ranking do BM25">
          <i className="fa-solid fa-arrow-down-short-wide" aria-hidden="true" />{" "}
          Top vetorial no BM25:{" "}
          <b>
            {m.vectorTopRankInBm25 ? `#${m.vectorTopRankInBm25}` : "ausente"}
          </b>
        </span>
        <span title="Posição da fonte top do BM25 no ranking do Vetorial">
          <i className="fa-solid fa-arrow-down-short-wide" aria-hidden="true" />{" "}
          Top BM25 no vetorial:{" "}
          <b>
            {m.bm25TopRankInVector ? `#${m.bm25TopRankInVector}` : "ausente"}
          </b>
        </span>
      </div>

      <div className="kqa-cmp-vote">
        <span className="kqa-modes-label">Qual respondeu melhor?</span>
        {VOTES.map((v) => (
          <PoButton
            key={v.id}
            type="button"
            className={`kqa-mode${vote === v.id ? " active" : ""}`}
            aria-pressed={vote === v.id}
            disabled={!canVote || voting}
            onClick={() => onVote(v.id)}
          >
            <i className={`fa-solid ${v.icon}`}></i> {v.label}
          </PoButton>
        ))}
      </div>
    </div>
  );
}

function ScoreLine({
  title,
  score,
}: {
  title: string;
  score: KnowledgeComparisonScoreDto;
}) {
  return (
    <div className="kqa-cmp-score-line">
      <span className="kqa-modes-label">{title}</span>
      <span>
        Vetorial <b>{score.vectorWinPct}%</b>
      </span>
      <span>
        BM25 <b>{score.bm25WinPct}%</b>
      </span>
      <span>
        Empate <b>{score.tiePct}%</b>
      </span>
      <span>
        Nenhum <b>{score.nonePct}%</b>
      </span>
      <span className="kqa-cmp-muted">
        {score.voted} de {score.totalComparisons} votada(s) · tempo médio{" "}
        {formatMs(score.avgVectorMs)} × {formatMs(score.avgBm25Ms)}
      </span>
    </div>
  );
}

/** Taxa "3/10 (30%)" sobre as perguntas avaliadas; "—" quando o método não rodou. */
function rate(count: number | null | undefined, evaluated: number): string {
  if (count === undefined || count === null || evaluated === 0) return "—";
  return `${count}/${evaluated} (${Math.round((100 * count) / evaluated)}%)`;
}

const GOLDEN_ROWS: {
  label: string;
  value: (m: RetrievalEvalMethodSummary) => string;
}[] = [
  { label: "Hit@1", value: (m) => rate(m.hitAt1, m.evaluated) },
  { label: "Hit@3", value: (m) => rate(m.hitAt3, m.evaluated) },
  { label: "Hit@5", value: (m) => rate(m.hitAt5, m.evaluated) },
  {
    label: "MRR",
    value: (m) =>
      m.mrr === undefined || m.mrr === null ? "—" : m.mrr.toFixed(3),
  },
  { label: "Tempo médio", value: (m) => formatMs(m.avgMs) },
  {
    label: "Vitórias exclusivas",
    value: (m) => (m.exclusiveWins ?? "—").toString(),
  },
];

function GoldenSetHeader({ m }: { m: RetrievalEvalMethodSummary }) {
  const status = STATUS_META[m.status] ?? STATUS_META.indisponivel;
  return (
    <th title={m.reason ?? undefined}>
      {METHOD_LABEL[m.method].label}{" "}
      <Pill color={status.color} soft>
        {status.label}
      </Pill>
    </th>
  );
}

/**
 * Comparativo OBJETIVO no conjunto de referência (golden set): hit@1/3/5, MRR, tempo médio e
 * vitórias exclusivas de cada método, lado a lado. Método indisponível mostra "—" e o motivo,
 * nunca um número inventado.
 */
export function GoldenSetComparison({
  run,
  running,
  onRun,
}: {
  run?: RetrievalEvalComparison | null;
  running: boolean;
  onRun: () => void;
}) {
  return (
    <div className="kqa-cmp-golden" data-testid="kqa-cmp-golden">
      <div className="kqa-cmp-golden-head">
        <PoButton
          type="button"
          className="btn-mini ghost"
          disabled={running}
          onClick={onRun}
        >
          {running ? (
            <>
              <i className="fa-solid fa-circle-notch fa-spin"></i> Avaliando…
            </>
          ) : (
            <>
              <i className="fa-solid fa-flask"></i> Avaliar no conjunto de
              referência
            </>
          )}
        </PoButton>
        {run && (
          <span className="kqa-cmp-muted">
            Última rodada: {new Date(run.runAt).toLocaleString("pt-BR")} ·{" "}
            {run.questions} pergunta(s) · top-{run.topK}
          </span>
        )}
      </div>

      {run && (
        <div className="kqa-cmp-golden-scroll">
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>Métrica</th>
                <GoldenSetHeader m={run.vector} />
                <GoldenSetHeader m={run.bm25} />
              </tr>
            </thead>
            <tbody>
              {GOLDEN_ROWS.map((row) => (
                <tr key={row.label}>
                  <td>{row.label}</td>
                  <td>{row.value(run.vector)}</td>
                  <td>{row.value(run.bm25)}</td>
                </tr>
              ))}
            </tbody>
          </PoTable>
          {[run.vector, run.bm25]
            .filter((m) => m.reason)
            .map((m) => (
              <div key={m.method} className="kqa-cmp-reason">
                <i className="fa-solid fa-circle-info"></i>{" "}
                {METHOD_LABEL[m.method].label}: {m.reason}
              </div>
            ))}
        </div>
      )}
    </div>
  );
}

/** Placar acumulado do comparativo no projeto ativo (do usuário e geral) e o comparativo objetivo. */
export function KnowledgeComparisonScoreboard({
  summary,
  goldenSet,
  goldenSetRunning,
  onRunGoldenSet,
}: {
  summary?: KnowledgeComparisonSummaryDto;
  goldenSet?: RetrievalEvalComparison | null;
  goldenSetRunning: boolean;
  onRunGoldenSet: () => void;
}) {
  return (
    <div className="kqa-cmp-board" data-testid="kqa-cmp-board">
      <span className="kqa-cmp-board-title">
        <i className="fa-solid fa-trophy"></i> Assertividade
      </span>
      {summary && <ScoreLine title="Você" score={summary.mine} />}
      {summary && <ScoreLine title="Projeto" score={summary.project} />}
      <GoldenSetComparison
        run={goldenSet}
        running={goldenSetRunning}
        onRun={onRunGoldenSet}
      />
    </div>
  );
}

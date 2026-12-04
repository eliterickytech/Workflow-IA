import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type {
  AskKnowledgeResponse,
  KnowledgeComparisonSummaryDto,
  KnowledgeQaMessage,
  RetrievalEvalComparison,
} from "../../types/api";
import { KnowledgeQaPage } from "./KnowledgeQaPage";

const compareResponse: AskKnowledgeResponse = {
  hasAnswer: true,
  answer: null,
  sources: [],
  mode: "compare",
  id: "msg-1",
  comparison: {
    vector: {
      method: "vector",
      status: "indisponivel",
      reason: "Sem chave de embedding (OpenAI) no projeto.",
      elapsedMs: 3,
      generationMs: 0,
      answer: null,
      sources: [],
    },
    bm25: {
      method: "bm25",
      status: "ok",
      elapsedMs: 42,
      generationMs: 900,
      answer: "Resposta pelo **BM25**",
      sources: [
        {
          title: "ciclo.md",
          source: "docs/ciclo.md",
          snippet: "trecho",
          lane: "bm25",
          score: 4.2,
        },
      ],
    },
    metrics: {
      commonSources: 0,
      jaccard: 0,
      vectorTopRankInBm25: null,
      bm25TopRankInVector: null,
    },
    vote: null,
  },
};

const summary: KnowledgeComparisonSummaryDto = {
  mine: {
    totalComparisons: 4,
    voted: 4,
    vectorWins: 1,
    bm25Wins: 2,
    ties: 1,
    none: 0,
    vectorWinPct: 25,
    bm25WinPct: 50,
    tiePct: 25,
    nonePct: 0,
    avgVectorMs: 300,
    avgBm25Ms: 50,
  },
  project: {
    totalComparisons: 10,
    voted: 8,
    vectorWins: 4,
    bm25Wins: 2,
    ties: 1,
    none: 1,
    vectorWinPct: 50,
    bm25WinPct: 25,
    tiePct: 12.5,
    nonePct: 12.5,
    avgVectorMs: 280,
    avgBm25Ms: 60,
  },
};

const goldenRun: RetrievalEvalComparison = {
  runId: "run-1",
  runAt: "2026-10-31T12:00:00Z",
  topK: 10,
  questions: 12,
  vector: {
    method: "vector",
    status: "indisponivel",
    reason: "Sem chave de embedding",
    evaluated: 0,
    unavailable: 12,
    hitAt1: null,
    hitAt3: null,
    hitAt5: null,
    mrr: null,
    avgMs: null,
    exclusiveWins: null,
  },
  bm25: {
    method: "bm25",
    status: "ok",
    reason: null,
    evaluated: 12,
    unavailable: 0,
    hitAt1: 6,
    hitAt3: 9,
    hitAt5: 10,
    mrr: 0.612,
    avgMs: 45,
    exclusiveWins: null,
  },
};

const mocks = vi.hoisted(() => ({
  ask: { mutateAsync: vi.fn(), isPending: false },
  vote: { mutateAsync: vi.fn(), isPending: false },
  runGolden: { mutate: vi.fn(), isPending: false },
  history: [] as KnowledgeQaMessage[],
  golden: null as RetrievalEvalComparison | null,
}));

vi.mock("../../hooks/useKnowledgeQa", () => ({
  useKnowledgeQa: () => mocks.ask,
  useKnowledgeQaHistory: () => ({ data: mocks.history }),
  useDeleteKnowledgeQaMessage: () => ({
    mutateAsync: vi.fn(),
    isPending: false,
  }),
  useVoteKnowledgeComparison: () => mocks.vote,
  useKnowledgeComparisonSummary: () => ({ data: summary }),
  useGoldenSetComparison: () => ({ data: mocks.golden }),
  useRunGoldenSetComparison: () => mocks.runGolden,
}));
vi.mock("../../components/feedback/Feedback", () => ({
  useConfirm: () => () => Promise.resolve(true),
  useToast: () => ({ success: vi.fn(), error: vi.fn() }),
}));
vi.mock("../../hooks/useLlmProviders", () => ({
  useLlmCliStatus: () => ({ data: [{ displayName: 'GPT', isDefault: true, preferredChannel: 'cli' }] }),
}));

describe("KnowledgeQaPage — Comparar: Vetorial × BM25", () => {
  it('mostra a preferencia atual e preserva o canal real de respostas antigas', () => {
    mocks.history = [{ id: 'old', mode: 'direct', question: 'Pergunta anterior', answer: 'Resposta anterior',
      hasAnswer: true, elapsedMs: 100, createdAt: new Date().toISOString(), queries: [], generationChannel: 'ApiKey' }];
    render(<KnowledgeQaPage />);
    expect(screen.getByTestId('kqa-selected-channel')).toHaveTextContent('GPT · CLI');
    expect(screen.getByTestId('kqa-used-channel')).toHaveTextContent('Gerado via API key');
  });
  beforeEach(() => {
    mocks.ask.mutateAsync.mockReset().mockResolvedValue(compareResponse);
    mocks.vote.mutateAsync.mockReset().mockResolvedValue(undefined);
    mocks.runGolden.mutate.mockReset();
    mocks.history = [];
    mocks.golden = null;
    Element.prototype.scrollTo = vi.fn();
  });

  it("seleciona o modo, envia compare e renderiza as duas colunas com status e métricas", async () => {
    const user = userEvent.setup();
    render(<KnowledgeQaPage />);

    await user.click(
      screen.getByRole("button", { name: /Comparar: Vetorial × BM25/ }),
    );
    expect(screen.getByTestId("kqa-cmp-board")).toHaveTextContent("BM25 50%");

    await user.type(
      screen.getByRole("textbox"),
      "como funciona o ciclo?{enter}",
    );

    expect(mocks.ask.mutateAsync).toHaveBeenCalledWith({
      question: "como funciona o ciclo?",
      mode: "compare",
      style: "direct",
    });
    const vector = await screen.findByTestId("kqa-cmp-vector");
    expect(vector).toHaveTextContent("indisponível");
    expect(vector).toHaveTextContent("Sem chave de embedding");
    const bm25 = screen.getByTestId("kqa-cmp-bm25");
    expect(bm25).toHaveTextContent("Resposta pelo BM25");
    expect(bm25).toHaveTextContent("ciclo.md");
    expect(screen.getByText(/fonte\(s\) em comum/)).toBeInTheDocument();
  });

  it("vota e marca o botão selecionado", async () => {
    const user = userEvent.setup();
    render(<KnowledgeQaPage />);
    await user.click(
      screen.getByRole("button", { name: /Comparar: Vetorial × BM25/ }),
    );
    await user.type(screen.getByRole("textbox"), "pergunta{enter}");
    await screen.findByTestId("kqa-cmp-bm25");

    const voteBar = screen.getByText("Qual respondeu melhor?").parentElement!;
    await user.click(within(voteBar).getByRole("button", { name: /BM25/ }));

    expect(mocks.vote.mutateAsync).toHaveBeenCalledWith({
      messageId: "msg-1",
      winner: "bm25",
    });
    await waitFor(() =>
      expect(
        within(voteBar).getByRole("button", { name: /BM25/ }),
      ).toHaveAttribute("aria-pressed", "true"),
    );
  });

  it("reabre uma comparação do histórico com as duas respostas e o voto", async () => {
    mocks.history = [
      {
        id: "msg-9",
        mode: "compare",
        question: "antiga",
        answer: null,
        hasAnswer: true,
        elapsedMs: 1200,
        createdAt: "2026-10-30T10:00:00Z",
        queries: [],
        comparison: { ...compareResponse.comparison!, vote: "tie" },
      },
    ];
    render(<KnowledgeQaPage />);

    expect(await screen.findByTestId("kqa-cmp-bm25")).toHaveTextContent(
      "ciclo.md",
    );
    const voteBar = screen.getByText("Qual respondeu melhor?").parentElement!;
    expect(
      within(voteBar).getByRole("button", { name: /Empate/ }),
    ).toHaveAttribute("aria-pressed", "true");
  });

  it("bloco do conjunto de referência: dispara a avaliação e mostra a tabela lado a lado", async () => {
    mocks.golden = goldenRun;
    const user = userEvent.setup();
    render(<KnowledgeQaPage />);
    await user.click(
      screen.getByRole("button", { name: /Comparar: Vetorial × BM25/ }),
    );

    const golden = screen.getByTestId("kqa-cmp-golden");
    expect(golden).toHaveTextContent("12 pergunta(s)");
    const mrr = within(golden).getByText("MRR").closest("tr")!;
    expect(mrr).toHaveTextContent("—");
    expect(mrr).toHaveTextContent("0.612");
    expect(within(golden).getByText("Hit@1").closest("tr")!).toHaveTextContent(
      "6/12 (50%)",
    );
    expect(golden).toHaveTextContent("Vetorial: Sem chave de embedding");

    await user.click(
      within(golden).getByRole("button", {
        name: /Avaliar no conjunto de referência/,
      }),
    );
    expect(mocks.runGolden.mutate).toHaveBeenCalled();
  });
});

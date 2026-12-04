import { PoBreadcrumb, PoButton, PoTextarea } from '../../components/po/Controls'
import { useEffect, useRef, useState } from 'react'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useDeleteKnowledgeQaMessage,
  useGoldenSetComparison,
  useKnowledgeComparisonSummary,
  useKnowledgeQa,
  useKnowledgeQaHistory,
  useRunGoldenSetComparison,
  useVoteKnowledgeComparison,
} from '../../hooks/useKnowledgeQa'
import { looksLikeHtml, renderMarkdownBody, sanitizeAnswerHtml } from '../../lib/markdown'
import type {
  AskKnowledgeResponse,
  KnowledgeComparisonWinner,
  KnowledgeQueryDto,
  KnowledgeValidationDto,
} from '../../types/api'
import { KnowledgeComparisonScoreboard, KnowledgeComparisonView } from './KnowledgeComparison'
import { QueryDetailsModal } from './QueryDetailsModal'
import { ScriptDetailsModal } from './ScriptDetailsModal'
import { useLlmCliStatus } from '../../hooks/useLlmProviders'
import '../../styles/knowledge-qa.css'

/**
 * Remove o bloco de fontes do corpo da resposta — as fontes já são exibidas
 * como chips estruturados abaixo do balão. Cobre os dois formatos: markdown
 * ("**Fontes**" + bullets no fim) e HTML (<section class='qa-fontes'>...</section>).
 * Se a lista estruturada vier vazia, mantém o texto como veio.
 */
function stripSourcesSection(answer: string, hasStructuredSources: boolean): string {
  if (!hasStructuredSources) return answer
  return answer
    .replace(/<section[^>]*qa-fontes[^>]*>[\s\S]*?<\/section>/gi, '')
    .replace(/\r?\n\*\*Fontes\*\*\s*(\r?\n(-|\*|\d+[.)]).*)*\s*$/, '')
}

/** Resposta -> HTML seguro: sanitiza se a LLM devolveu HTML (template .html),
 *  senão renderiza o markdown legado. */
function answerHtml(answer: string, hasStructuredSources: boolean): string {
  const body = stripSourcesSection(answer, hasStructuredSources)
  return looksLikeHtml(body)
    ? sanitizeAnswerHtml(body)
    : renderMarkdownBody(body, { citations: true })
}

type Exchange = {
  id?: string
  question: string
  loading: boolean
  response?: AskKnowledgeResponse
  error?: string
  /** Início da chamada, para o cronômetro e para o tempo final. */
  startedAt: number
  elapsedMs?: number
}

/**
 * Cronômetro do "Consultando…".
 *
 * Uma pergunta que precisa ler o código-fonte passa de 100 segundos. Sem contador o
 * usuário não distingue "demorando" de "travou", e desiste ou repete a pergunta.
 */
function ElapsedTime({ since }: { since: number }) {
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [])

  return <span className="kqa-elapsed">Tempo decorrido: {formatElapsed(now - since)}</span>
}

/**
 * Tempo decorrido FINAL, exibido depois que a resposta chega.
 *
 * O contador ao vivo vivia so no estado "Consultando…" e sumia junto com ele — o dado que
 * mais interessa comparar entre perguntas (esta levou 8s, aquela 2min) desaparecia no
 * instante em que passava a ser comparavel. Fica em todos os desfechos, inclusive erro, e
 * sobrevive ao recarregamento porque `elapsedMs` vem do historico.
 */
function ElapsedTotal({ ms }: { ms?: number }) {
  if (ms === undefined) return null

  return (
    <span className="kqa-elapsed kqa-elapsed-final" title="Tempo total desta pergunta">
      <i className="fa-regular fa-clock"></i> {formatElapsed(ms)}
    </span>
  )
}

/** Segundos até 1 minuto; a partir daí minuto e segundo, que é a escala real aqui. */
function formatElapsed(ms: number): string {
  const total = Math.max(0, Math.floor(ms / 1000))
  if (total < 60) return `${total}s`
  return `${Math.floor(total / 60)}min ${String(total % 60).padStart(2, '0')}s`
}

/**
 * Direto, Detalhado e Passo a passo mudam o ESTILO da resposta; `Base de dados`
 * muda a ORIGEM — em vez do RAG documental, consulta a base do produto (RIC-229).
 * São eixos diferentes convivendo na mesma fileira, por decisão de produto.
 */
const MODES: { id: string; label: string; icon: string }[] = [
  { id: 'direct', label: 'Direto', icon: 'fa-bolt' },
  { id: 'details', label: 'Detalhado', icon: 'fa-align-left' },
  { id: 'guide', label: 'Passo a passo', icon: 'fa-list-ol' },
  { id: 'database', label: 'Base de dados', icon: 'fa-database' },
  { id: 'compare', label: 'Comparar: Vetorial × BM25', icon: 'fa-scale-balanced' },
]

const DATABASE_MODE = 'database'

/**
 * Comparativo de busca: a mesma pergunta respondida duas vezes, uma só com as fontes da busca
 * vetorial e outra só com as do BM25, para o usuário votar na mais assertiva. As duas respostas
 * usam o estilo Direto, para a diferença vir da busca e não do formato.
 */
const COMPARE_MODE = 'compare'

/**
 * "Pergunte para IA" (RIC-20): Q&A sobre a base de conhecimento (RAG). O usuário
 * pergunta em linguagem natural e recebe uma resposta fundamentada, com as fontes
 * citadas. Modos filtram a lane (Documentação, Código, Memórias, Padrões).
 */
export function KnowledgeQaPage() {
  const providerStatus = useLlmCliStatus()
  const defaultProvider = providerStatus.data?.find((p) => p.isDefault)
  const preferred = defaultProvider?.preferredChannel
  const selectedChannel = preferred === 'api' ? 'API key' : preferred === 'cli' ? 'CLI' : 'Automatico'
  const ask = useKnowledgeQa()
  const history = useKnowledgeQaHistory()
  const removeMessage = useDeleteKnowledgeQaMessage()
  const voteComparison = useVoteKnowledgeComparison()
  const [mode, setMode] = useState('direct')
  const summary = useKnowledgeComparisonSummary(mode === COMPARE_MODE)
  const goldenSet = useGoldenSetComparison(mode === COMPARE_MODE)
  const runGoldenSet = useRunGoldenSetComparison()
  const [input, setInput] = useState('')
  const [thread, setThread] = useState<Exchange[]>([])
  const [openQueries, setOpenQueries] = useState<KnowledgeQueryDto[] | null>(null)
  const [openScript, setOpenScript] = useState<{ script: string; validation?: KnowledgeValidationDto | null } | null>(
    null,
  )
  const threadRef = useRef<HTMLDivElement>(null)
  const hydrated = useRef(false)
  const confirm = useConfirm()
  const toast = useToast()

  // O historico entra UMA vez, na primeira carga. Reidratar a cada refetch
  // descartaria o que o usuario acabou de perguntar nesta sessao.
  useEffect(() => {
    if (hydrated.current || !history.data) return
    hydrated.current = true
    setThread(
      history.data.map((message) => ({
        id: message.id,
        question: message.question,
        loading: false,
        startedAt: new Date(message.createdAt).getTime(),
        elapsedMs: message.elapsedMs,
        response: {
          hasAnswer: message.hasAnswer,
          answer: message.answer,
          sources: [],
          mode: message.mode,
          queries: message.queries,
          id: message.id,
          kind: message.kind,
          script: message.script,
          comparison: message.comparison,
          generationChannel: message.generationChannel,
        },
      })),
    )
  }, [history.data])

  const remove = async (index: number, question: string, id?: string) => {
    const ok = await confirm({
      title: 'Apagar esta pergunta?',
      message: (
        <>
          A pergunta <b>{question.length > 80 ? `${question.slice(0, 80)}…` : question}</b> e a resposta dela serão
          apagadas. Não dá para desfazer.
        </>
      ),
      confirmLabel: 'Apagar',
      cancelLabel: 'Cancelar',
    })
    if (!ok) return

    try {
      if (id) await removeMessage.mutateAsync(id)
      setThread((t) => t.filter((_, i) => i !== index))
    } catch {
      toast.error('Não foi possível apagar', 'Tente novamente em instantes.')
    }
  }

  /** Voto otimista: marca o botão na hora e desfaz se a gravação falhar. */
  const vote = async (index: number, id: string, winner: KnowledgeComparisonWinner) => {
    const setVote = (value: KnowledgeComparisonWinner | null | undefined) =>
      setThread((t) =>
        t.map((ex, i) =>
          i === index && ex.response?.comparison
            ? { ...ex, response: { ...ex.response, comparison: { ...ex.response.comparison, vote: value } } }
            : ex,
        ),
      )
    const previous = thread[index]?.response?.comparison?.vote
    setVote(winner)
    try {
      await voteComparison.mutateAsync({ messageId: id, winner })
    } catch {
      setVote(previous)
      toast.error('Não foi possível registrar o voto', 'Tente novamente em instantes.')
    }
  }

  const scrollDown = () =>
    setTimeout(() => threadRef.current?.scrollTo({ top: threadRef.current.scrollHeight, behavior: 'smooth' }), 60)

  const send = async () => {
    const q = input.trim()
    if (!q || ask.isPending) return
    const idx = thread.length
    const startedAt = Date.now()
    setThread((t) => [...t, { question: q, loading: true, startedAt }])
    setInput('')
    scrollDown()
    try {
      const res = await ask.mutateAsync(
        mode === COMPARE_MODE ? { question: q, mode, style: 'direct' } : { question: q, mode },
      )
      setThread((t) =>
        t.map((ex, i) =>
          i === idx ? { ...ex, loading: false, response: res, id: res.id ?? undefined, elapsedMs: Date.now() - startedAt } : ex,
        ),
      )
    } catch (ex: unknown) {
      const err = ex as { response?: { data?: { message?: string } } }
      setThread((t) =>
        t.map((ex, i) =>
          i === idx
            ? {
                ...ex,
                loading: false,
                elapsedMs: Date.now() - startedAt,
                error: err.response?.data?.message ?? 'Falha ao consultar a base.',
              }
            : ex,
        ),
      )
    }
    scrollDown()
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Conhecimento</li>
          <li>Pergunte para IA</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">
            <i className="fa-solid fa-comments"></i> Pergunte para IA
          </h1>
        </div>
      </div>

      <div className="kqa-wrap">
        <p className="muted" data-testid="kqa-selected-channel">
          Geracao das proximas respostas: <b>{defaultProvider?.displayName ?? 'LLM padrao'} · {selectedChannel}</b>.
          {' '}<a href="/settings/personal">Alterar em Configuracao pessoal</a>
        </p>
        <div className="kqa-modes">
          <span className="kqa-modes-label">Modo</span>
          {MODES.map((m) => (
            <PoButton
              key={m.id}
              type="button"
              className={`kqa-mode${mode === m.id ? ' active' : ''}`}
              onClick={() => setMode(m.id)}
            >
              <i className={`fa-solid ${m.icon}`}></i> {m.label}
            </PoButton>
          ))}
        </div>

        {mode === COMPARE_MODE && (
          <KnowledgeComparisonScoreboard
            summary={summary.data}
            goldenSet={goldenSet.data}
            goldenSetRunning={runGoldenSet.isPending}
            onRunGoldenSet={() =>
              runGoldenSet.mutate(undefined, {
                onError: (ex: unknown) => {
                  const err = ex as { response?: { data?: { message?: string } } }
                  toast.error('Não foi possível avaliar', err.response?.data?.message ?? 'Tente novamente em instantes.')
                },
              })
            }
          />
        )}

        <div className="kqa-thread" ref={threadRef}>
          {thread.length === 0 && (
            <div className="kqa-empty">
              <i className={`fa-solid ${mode === DATABASE_MODE ? 'fa-database' : 'fa-robot'}`}></i>
              {mode === DATABASE_MODE
                ? 'Pergunte sobre os dados do produto — por exemplo, quantas empresas estão cadastradas e ativas. A consulta é executada de verdade no banco e você pode conferi-la na resposta.'
                : mode === COMPARE_MODE
                ? 'Faça uma pergunta e veja, lado a lado, a resposta montada só com a busca vetorial e só com a busca BM25. Depois vote em qual respondeu melhor.'
                : 'Faça uma pergunta sobre o projeto. As respostas são fundamentadas na base de conhecimento (RAG), com as fontes citadas — e nada é inventado.'}
            </div>
          )}

          {thread.map((ex, i) => (
            <div key={i} className="u-col u-gap-10">
              <div className="kqa-msg user">
                {/* O apagar fica na PERGUNTA porque é ela que o usuário reconhece;
                    a resposta vai junto, são um documento só no banco. */}
                <PoButton
                  type="button"
                  className="kqa-remove"
                  title="Apagar esta pergunta e a resposta"
                  aria-label="Apagar esta pergunta e a resposta"
                  disabled={ex.loading || removeMessage.isPending}
                  onClick={() => remove(i, ex.question, ex.id)}
                >
                  <i className="fa-solid fa-trash-can"></i>
                </PoButton>
                <div className="kqa-bubble">{ex.question}</div>
                <span className="kqa-ava user">
                  <i className="fa-solid fa-user"></i>
                </span>
              </div>

              <div className="kqa-msg">
                <span className="kqa-ava bot">
                  <i className="fa-solid fa-robot"></i>
                </span>
                {ex.loading ? (
                  <div className="kqa-bubble kqa-loading">
                    <span>
                      <i className="fa-solid fa-circle-notch fa-spin"></i>{' '}
                      {mode === DATABASE_MODE
                        ? 'Consultando a base de dados…'
                        : mode === COMPARE_MODE
                          ? 'Comparando busca vetorial e BM25…'
                          : 'Consultando a base de conhecimento…'}
                    </span>
                    <ElapsedTime since={ex.startedAt} />
                  </div>
                ) : ex.error ? (
                  <div className="kqa-bubble kqa-nf">
                    <div className="kqa-nf-head">
                      <i className="fa-solid fa-triangle-exclamation"></i> Erro
                    </div>
                    {ex.error}
                  </div>
                ) : ex.response?.mode === COMPARE_MODE && ex.response.comparison ? (
                  <KnowledgeComparisonView
                    comparison={ex.response.comparison}
                    vote={ex.response.comparison.vote}
                    canVote={!!ex.id}
                    voting={voteComparison.isPending}
                    onVote={(winner) => ex.id && vote(i, ex.id, winner)}
                    renderAnswer={answerHtml}
                  />
                ) : ex.response && !ex.response.hasAnswer && ex.response.mode === DATABASE_MODE ? (
                  // No modo Base de dados, "sem resposta" normalmente significa que o
                  // agente esta PERGUNTANDO para desambiguar — a mensagem dele e a
                  // resposta util, e nao um estado de falha.
                  <div className="kqa-bubble">
                    <div
                      className="kqa-answer"
                      dangerouslySetInnerHTML={{ __html: answerHtml(ex.response.answer ?? '', false) }}
                    />
                    {(ex.response.queries?.length ?? 0) > 0 && (
                      <PoButton
                        type="button"
                        className="kqa-query-link"
                        onClick={() => setOpenQueries(ex.response!.queries!)}
                      >
                        <i className="fa-solid fa-database"></i> Veja a consulta
                      </PoButton>
                    )}
                  </div>
                ) : ex.response && !ex.response.hasAnswer ? (
                  <div className="kqa-bubble kqa-nf">
                    <div className="kqa-nf-head">
                      <i className="fa-solid fa-circle-question"></i> Sem resposta na base
                    </div>
                    Não encontrei conteúdo suficiente na base de conhecimento para responder com segurança. Tente reformular a
                    pergunta ou trocar o modo de consulta.
                  </div>
                ) : ex.response ? (
                  <div className="kqa-bubble">
                    <div
                      className="kqa-answer"
                      dangerouslySetInnerHTML={{
                        __html: answerHtml(ex.response.answer ?? '', ex.response.sources.length > 0),
                      }}
                    />
                    {ex.response.script ? (
                      <PoButton
                        type="button"
                        className="kqa-query-link"
                        onClick={() =>
                          setOpenScript({ script: ex.response!.script!, validation: ex.response!.validation })
                        }
                      >
                        <i className="fa-solid fa-file-code"></i> Veja o script
                      </PoButton>
                    ) : (
                      (ex.response.queries?.length ?? 0) > 0 && (
                        <PoButton
                          type="button"
                          className="kqa-query-link"
                          onClick={() => setOpenQueries(ex.response!.queries!)}
                        >
                          <i className="fa-solid fa-database"></i> Veja a consulta
                        </PoButton>
                      )
                    )}
                    {ex.response.sources.length > 0 && (
                      <div className="kqa-sources">
                        <span className="kqa-sources-label">
                          <i className="fa-solid fa-book"></i> Fontes
                        </span>
                        {ex.response.sources.map((s, si) => (
                          <span key={si} className="kqa-source" title={`${s.lane} · ${s.snippet}`}>
                            [{si + 1}] {s.title}
                          </span>
                        ))}
                      </div>
                    )}
                  </div>
                ) : null}
                {!ex.loading && ex.response && <span className="kqa-elapsed" data-testid="kqa-used-channel">
                  {ex.response.generationChannel === 'ApiKey' ? 'Gerado via API key'
                    : ex.response.generationChannel === 'Cli' ? 'Gerado via CLI'
                    : ex.response.generationChannel === 'Mixed' ? 'Gerado via API key e CLI'
                    : ex.response.generationChannel === 'None' ? 'Sem geracao pela LLM'
                    : 'Canal nao registrado nesta resposta antiga'}
                </span>}
                {!ex.loading && <ElapsedTotal ms={ex.elapsedMs} />}
              </div>
            </div>
          ))}
        </div>

        <form
          className="kqa-composer"
          onSubmit={(e) => {
            e.preventDefault()
            send()
          }}
        >
          <PoTextarea
            className="form-input"
            placeholder={
              mode === DATABASE_MODE
                ? 'Pergunte sobre os dados… (Enter envia, Shift+Enter quebra linha)'
                : 'Pergunte algo sobre o projeto… (Enter envia, Shift+Enter quebra linha)'
            }
            value={input}
            onChange={(e) => setInput(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault()
                send()
              }
            }}
          />
          <PoButton type="submit" className="btn-mini brand" disabled={ask.isPending || !input.trim()}>
            {ask.isPending ? (
              <>
                <i className="fa-solid fa-circle-notch fa-spin"></i>
              </>
            ) : (
              <>
                <i className="fa-solid fa-paper-plane"></i> Perguntar
              </>
            )}
          </PoButton>
        </form>
      </div>

      {openQueries && <QueryDetailsModal queries={openQueries} onClose={() => setOpenQueries(null)} />}
      {openScript && (
        <ScriptDetailsModal
          script={openScript.script}
          validation={openScript.validation}
          onClose={() => setOpenScript(null)}
        />
      )}
    </div>
  )
}

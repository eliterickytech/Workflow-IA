import { PoButton, PoInput, PoSelect } from '../po/Controls'
import { useState } from 'react'
import { useSetDefaultLlmProvider, useUpdateMySettings } from '../../hooks/useUserSettings'
import { useReprobeLlmCli } from '../../hooks/useLlmProviders'
import { installPrerequisites } from '../../hooks/usePreflight'
import { useToast } from '../feedback/Feedback'
import { CliTerminal } from '../cli/CliTerminal'
import type { PreflightStepEvent } from '../../types/api'
import type { LlmRow } from './LlmProvidersModule'

interface Props {
  row: LlmRow
  projectId?: string
  onClose: () => void
  onChanged: () => void
}

function errMessage(e: unknown): string {
  const ax = e as { response?: { data?: { message?: string } } }
  return ax?.response?.data?.message || (e instanceof Error ? e.message : 'Falha na operacao.')
}

/** Prompt trivial do teste de conexao — deve casar com o SmokePrompt do CliHub. */
const SMOKE_PROMPT = 'responda apenas OK'

/**
 * Slider unico de configuracao de uma LLM (RIC-146): sequencia CLI (obrigatoria:
 * instalar + autenticar no PTY), API token (opcional), definir padrao (toggle
 * single-select) e testar conexao. Salvar a CLI/token adiciona a LLM ao perfil.
 */
export function LlmConfigSlider({ row, projectId, onClose, onChanged }: Props) {
  const update = useUpdateMySettings(projectId)
  const setDefault = useSetDefaultLlmProvider(projectId)
  const reprobe = useReprobeLlmCli(projectId)
  const toast = useToast()
  const [token, setToken] = useState('')
  const [showToken, setShowToken] = useState(false)
  const [steps, setSteps] = useState<PreflightStepEvent[]>([])
  const [installing, setInstalling] = useState(false)
  const [authOpen, setAuthOpen] = useState(false)
  const [testOpen, setTestOpen] = useState(false)
  const [testResult, setTestResult] = useState<'ok' | 'fail' | null>(null)
  const [preferredChannel, setPreferredChannel] = useState<'api' | 'cli'>(
    row.preferredChannel ?? (row.cliTool !== 'kiro' && row.hasApiToken ? 'api' : 'cli'),
  )

  const isKiro = row.cliTool === 'kiro'
  const cliInstalled = row.cliInstalled
  const cliAuth = row.authenticated === true
  const cliDone = cliInstalled && cliAuth

  const ensureInProfile = async () => {
    if (row.inProfile) return
    await update.mutateAsync({ llmProviders: [{ llmProviderId: row.id, ensure: true }] })
  }

  const runInstall = async () => {
    if (!row.cliPrerequisiteKey || installing) return
    setSteps([])
    setInstalling(true)
    try {
      await installPrerequisites([row.cliPrerequisiteKey], (ev) => setSteps((prev) => [...prev, ev]))
      await reprobeSnapshot()
      onChanged()
      toast.success('CLI instalada.')
    } catch (e) {
      toast.error(errMessage(e))
    } finally {
      setInstalling(false)
    }
  }

  /** Re-sonda a CLI no host e regrava o snapshot no banco (installed/authenticated),
   *  para a grid refletir sem depender de um probe a cada abertura. */
  const reprobeSnapshot = async () => {
    try {
      await reprobe.mutateAsync(row.id)
    } catch {
      // snapshot fica como estava; o proximo re-teste tenta de novo
    }
  }

  // Backend detectou o callback de sucesso do login no PTY e JA gravou
  // authenticated=true no banco (evento LoginSucceeded): so refetch — reprobe aqui
  // poderia SOBRESCREVER o true com um smoke que falha por outro motivo (copilot).
  const onAuthSucceeded = async () => {
    try {
      await ensureInProfile()
    } catch {
      // se falhar o ensure, o refetch ainda reflete o estado real da CLI
    }
    onChanged()
    toast.success('CLI autenticada.')
    setAuthOpen(false)
  }

  const onAuthExit = async (code: number) => {
    try {
      await ensureInProfile()
    } catch {
      // se falhar o ensure, o refetch ainda reflete o estado real da CLI
    }
    if (code === 0) {
      // Exit 0 do subcomando de login: o backend ja marcou authenticated=true
      // ANTES de encaminhar o Exit (CliLoginAuthMonitor) — refetch basta.
      onChanged()
      setAuthOpen(false)
      return
    }
    await reprobeSnapshot()
    onChanged()
  }

  const saveToken = async () => {
    if (!token.trim()) return
    try {
      await update.mutateAsync({ llmProviders: [{ llmProviderId: row.id, apiToken: token.trim() }] })
      setToken('')
      onChanged()
      toast.success(isKiro ? 'Chave de automacao Kiro salva.' : 'Token de API salvo.')
    } catch (e) {
      toast.error(errMessage(e))
    }
  }

  const toggleDefault = async () => {
    if (row.isDefault) return
    try {
      await ensureInProfile()
      await setDefault.mutateAsync(row.id)
      onChanged()
      toast.success(`${row.displayName} definida como padrao.`)
    } catch (e) {
      toast.error(errMessage(e))
    }
  }

  const saveChannel = async () => {
    try {
      await update.mutateAsync({ llmProviders: [{ llmProviderId: row.id, preferredChannel }] })
      onChanged()
      toast.success('Preferencia de geracao salva.')
    } catch (e) {
      toast.error(errMessage(e))
    }
  }

  const runTest = () => {
    setTestResult(null)
    setTestOpen(true)
  }

  const onTestExit = async (code: number) => {
    setTestResult(code === 0 ? 'ok' : 'fail')
    if (code !== 0) {
      // Exit 0 do smoke ja foi persistido pelo backend (CliLoginAuthMonitor);
      // reprobe so na falha, para registrar o detalhe do problema.
      await reprobeSnapshot()
    }
    onChanged()
  }

  const glyph = (status: string) => (status === 'Ok' ? '[ok]' : status === 'Failed' ? '[x]' : '...')

  return (
    <div className="llmc-overlay" onClick={onClose}>
      <aside className="llmc-panel" onClick={(e) => e.stopPropagation()}>
        <header className="llmc-head">
          {(row.icon ?? '').trim().startsWith('<svg') ? (
            <span className="llmc-av" style={{ background: '#fff' }} dangerouslySetInnerHTML={{ __html: row.icon! }} />
          ) : (
            <span className="llmc-av" style={{ background: row.color ?? '#8b5cf6' }}>
              <i className={row.icon ?? 'fa-solid fa-microchip'}></i>
            </span>
          )}
          <div className="llmc-titles">
            <b>Configurar IA &amp; Integrações</b>
            <small>{row.displayName}{row.cliTool ? ` · ${row.cliTool}` : ''}</small>
          </div>
          <PoButton type="button" className="llmc-x" onClick={onClose} aria-label="Fechar">
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </header>

        <div className="llmc-body">
          <section className={`llmc-step${cliDone ? ' done' : ''}`}>
            <div className="llmc-step-h">
              <span className="llmc-n">1</span>
              <b>CLI da LLM</b>
              <span className="llmc-req opt">{isKiro ? 'Obrigatorio' : 'Alternativa a API key'}</span>
            </div>
            <div className={`llmc-status ${cliInstalled ? 'ok' : 'no'}`}>
              <i className={`fa-solid ${cliInstalled ? 'fa-circle-check' : 'fa-circle-xmark'}`}></i>
              CLI {cliInstalled ? 'instalada' : 'nao instalada'}
            </div>
            <div className={`llmc-status ${cliAuth ? 'ok' : 'no'}`}>
              <i className={`fa-solid ${cliAuth ? 'fa-circle-check' : 'fa-circle-xmark'}`}></i>
              {cliAuth ? 'autenticada' : 'nao autenticada'}
            </div>
            <div className="llmc-btns">
              {isKiro && <PoButton type="button" className="llmc-btn" onClick={() => { onClose(); document.getElementById('ambiente')?.scrollIntoView({ behavior: 'smooth', block: 'start' }) }}>Configurar caminho em Ambiente</PoButton>}
              {!cliInstalled && isKiro && <p className="llmc-hint">Instale pelo site oficial kiro.dev e informe o caminho em Ambiente.</p>}
              {!cliInstalled && !isKiro && (
                <PoButton type="button" className="llmc-btn brand" onClick={runInstall} disabled={installing || !row.cliPrerequisiteKey}>
                  {installing ? 'Instalando...' : 'Instalar CLI'}
                </PoButton>
              )}
              {cliInstalled && !authOpen && (
                <PoButton type="button" className="llmc-btn" onClick={() => setAuthOpen(true)}>
                  {cliAuth ? 'Reautenticar' : 'Autenticar'}
                </PoButton>
              )}
            </div>
            {steps.length > 0 && (
              <pre className="llmc-log">
                {steps.map((s) => `${glyph(s.status)} ${s.label}${s.detail ? ` — ${s.detail}` : ''}`).join('\n')}
              </pre>
            )}
            {authOpen && (
              <div className="llmc-term">
                <p className="llmc-hint">Conclua o login no navegador quando o codigo e a URL aparecerem abaixo.</p>
                <CliTerminal llmProviderId={row.id} mode="login" onExit={onAuthExit} onAuthenticated={onAuthSucceeded} />
              </div>
            )}
          </section>

          <section className="llmc-step">
            <div className="llmc-step-h">
              <span className="llmc-n">2</span>
              <b>{isKiro ? 'Chave de automacao da CLI' : 'API token'}</b>
              <span className="llmc-req opt">Opcional</span>
            </div>
            <div className="llmc-field">
              <div className="llmc-inp">
                <i className="fa-solid fa-key"></i>
                <PoInput
                  type={showToken ? 'text' : 'password'}
                  autoComplete="new-password"
                  value={token}
                  placeholder={row.hasApiToken ? '•••• deixe em branco para manter' : (isKiro ? 'Cole a chave de automacao Kiro' : 'Cole o token de API')}
                  onChange={(e) => setToken(e.target.value)}
                />
                <PoButton type="button" title={showToken ? 'Ocultar' : 'Mostrar'} onClick={() => setShowToken((v) => !v)}>
                  <i className={`fa-solid ${showToken ? 'fa-eye-slash' : 'fa-eye'}`}></i>
                </PoButton>
              </div>
              <PoButton type="button" className="llmc-btn brand" onClick={saveToken} disabled={update.isPending || !token.trim()}>
                Salvar
              </PoButton>
            </div>
          </section>

          <section className="llmc-step">
            <div className="llmc-step-h">
              <span className="llmc-n">3</span>
              <b>Canal de geracao</b>
            </div>
            <label htmlFor="llm-preferred-channel">Como gerar as respostas das consultas</label>
            <div className="llmc-field">
              <PoSelect id="llm-preferred-channel" value={preferredChannel} onChange={(e) => setPreferredChannel(e.target.value as 'api' | 'cli')} disabled={update.isPending}>
                <option value="api" disabled={isKiro}>API key</option>
                <option value="cli">CLI</option>
              </PoSelect>
              <PoButton className="llmc-btn brand" onClick={saveChannel} disabled={update.isPending || row.preferredChannel === preferredChannel}>Salvar preferencia</PoButton>
            </div>
            <p className="llmc-hint">A escolha vale mesmo com os dois metodos configurados. Se houver falha, a consulta informa o erro sem trocar de canal.</p>
            <p className="llmc-hint">Os embeddings da busca RAG continuam usando a API key OpenAI cadastrada, mesmo com geracao pela CLI.</p>
            {!row.preferredChannel && <p className="llmc-hint">Salve uma preferencia para substituir a selecao automatica atual.</p>}
          </section>

          <section className="llmc-step">
            <div className="llmc-step-h">
              <span className="llmc-n">4</span>
              <b>Padrao</b>
            </div>
            <div className="llmc-toggle">
              <PoButton
                type="button"
                className={`llmc-switch${row.isDefault ? '' : ' off'}`}
                role="switch"
                aria-checked={row.isDefault}
                disabled={row.isDefault || setDefault.isPending}
                onClick={toggleDefault}
              >
                <span className="knob"></span>
              </PoButton>
              <div className="llmc-toggle-txt">
                <b>Definir como LLM padrao</b>
                <span>Apenas 1 padrao ativo — liga esta e desliga a anterior.</span>
              </div>
            </div>
          </section>

          <section className="llmc-step">
            <div className="llmc-step-h">
              <span className="llmc-n">5</span>
              <b>Testar conexao da CLI</b>
            </div>
            <p className="llmc-hint">
              Envia um prompt trivial a CLI e mostra a resposta da LLM no terminal abaixo. Responder
              com exit 0 confirma que a CLI esta autenticada e pronta para uso.
            </p>
            <div className="llmc-btns">
              <PoButton type="button" className="llmc-btn" onClick={runTest} disabled={testOpen && testResult === null}>
                {testOpen && testResult === null ? 'Testando...' : 'Testar agora'}
              </PoButton>
            </div>
            {testOpen && (
              <div className="llmc-term">
                <CliTerminal
                  key={`test-${row.id}`}
                  llmProviderId={row.id}
                  mode="test"
                  testPrompt={SMOKE_PROMPT}
                  onExit={onTestExit}
                />
              </div>
            )}
            {testResult === 'ok' && (
              <div className="llmc-status ok" style={{ marginTop: 8 }}>
                <i className="fa-solid fa-circle-check"></i> Respondeu — CLI autenticada e pronta para uso
              </div>
            )}
            {testResult === 'fail' && (
              <div className="llmc-status no" style={{ marginTop: 8 }}>
                <i className="fa-solid fa-circle-xmark"></i> Nao respondeu (exit != 0) — verifique a CLI/autenticacao
              </div>
            )}
          </section>

          <div className="llmc-note">
            <i className="fa-solid fa-circle-info"></i>
            {isKiro ? 'Kiro pode executar no Worker local ou remoto. A chave autentica a CLI; login local tem precedencia. API de inferencia nao homologada.' : 'As consultas usam o canal salvo acima para a LLM padrao. Nas atividades, voce pode escolher o canal a cada execucao. O teste acima verifica somente a CLI.'}
          </div>
        </div>
      </aside>
    </div>
  )
}

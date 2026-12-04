import { PoButton } from '../po/Controls'
// Tour guiado com o mascote do Portal (RIC-194). Componente reutilizavel:
// cada tela declara seus passos (seletor CSS + titulo + texto) e o robozinho
// apresenta um balao ancorado ao elemento, com destaque visual, navegacao
// avancar/voltar/pular e persistencia de "ja visto" por tela (localStorage).
// Um botao flutuante com o robo permite reassistir o tour a qualquer momento.
import { useCallback, useEffect, useMemo, useState } from 'react'
import '../../styles/tour.css'

export interface TourStep {
  /** Seletor CSS do elemento a destacar; vazio = balao centralizado (boas-vindas). */
  target?: string
  title: string
  text: string
  /** Posicao preferida do balao em relacao ao alvo. */
  placement?: 'top' | 'bottom' | 'left' | 'right'
}

interface GuidedTourProps {
  /** Identificador da tela — chave de persistencia `pb-tour-seen:{tourId}`. */
  tourId: string
  steps: TourStep[]
  /** Inicia sozinho na primeira visita (default true). */
  autoStart?: boolean
}

const seenKey = (tourId: string) => `pb-tour-seen:${tourId}`

interface Anchor {
  rect: DOMRect | null
}

export function GuidedTour({ tourId, steps, autoStart = true }: GuidedTourProps) {
  const [active, setActive] = useState(false)
  const [index, setIndex] = useState(0)
  const [anchor, setAnchor] = useState<Anchor>({ rect: null })

  const step = steps[index]

  const start = useCallback(() => {
    setIndex(0)
    setActive(true)
  }, [])

  const finish = useCallback(() => {
    setActive(false)
    try {
      localStorage.setItem(seenKey(tourId), new Date().toISOString())
    } catch {
      /* storage indisponivel (modo privado): tour so nao persiste */
    }
  }, [tourId])

  useEffect(() => {
    if (!autoStart) return
    let seen: boolean
    try {
      seen = localStorage.getItem(seenKey(tourId)) !== null
    } catch {
      seen = true
    }
    if (!seen) start()
  }, [autoStart, tourId, start])

  useEffect(() => {
    if (!active || !step) return
    const measure = () => {
      if (!step.target) {
        setAnchor({ rect: null })
        return
      }
      const el = document.querySelector(step.target)
      if (!el) {
        setAnchor({ rect: null })
        return
      }
      el.scrollIntoView({ block: 'nearest', behavior: 'smooth' })
      setAnchor({ rect: el.getBoundingClientRect() })
    }
    measure()
    window.addEventListener('resize', measure)
    window.addEventListener('scroll', measure, true)
    return () => {
      window.removeEventListener('resize', measure)
      window.removeEventListener('scroll', measure, true)
    }
  }, [active, step])

  const balloonStyle = useMemo<React.CSSProperties>(() => {
    const rect = anchor.rect
    if (!rect) {
      return { top: '50%', left: '50%', transform: 'translate(-50%, -50%)' }
    }
    const placement = step?.placement ?? 'bottom'
    const gap = 14
    const clamp = (v: number, min: number, max: number) => Math.min(Math.max(v, min), max)
    const midX = clamp(rect.left + rect.width / 2, 190, window.innerWidth - 190)
    if (placement === 'top')
      return { left: midX, top: Math.max(rect.top - gap, 12), transform: 'translate(-50%, -100%)' }
    if (placement === 'left')
      return { left: Math.max(rect.left - gap, 12), top: rect.top + rect.height / 2, transform: 'translate(-100%, -50%)' }
    if (placement === 'right')
      return { left: Math.min(rect.right + gap, window.innerWidth - 12), top: rect.top + rect.height / 2, transform: 'translateY(-50%)' }
    return { left: midX, top: Math.min(rect.bottom + gap, window.innerHeight - 12) }
  }, [anchor, step])

  const highlightStyle = useMemo<React.CSSProperties | null>(() => {
    const rect = anchor.rect
    if (!rect) return null
    const pad = 6
    return {
      left: rect.left - pad,
      top: rect.top - pad,
      width: rect.width + pad * 2,
      height: rect.height + pad * 2,
    }
  }, [anchor])

  if (!active) {
    return (
      <PoButton
        type="button"
        className="tour-fab"
        title="Rever o tour desta tela"
        aria-label="Rever o tour desta tela"
        onClick={start}
      >
        <i className="fa-solid fa-robot" />
      </PoButton>
    )
  }

  const last = index === steps.length - 1

  return (
    <div className="tour-layer" role="dialog" aria-modal="true" aria-label="Tour guiado">
      <div className="tour-backdrop" onClick={finish} />
      {highlightStyle && <div className="tour-highlight" style={highlightStyle} />}

      <div className="tour-balloon" style={balloonStyle}>
        <span className="tour-bot" aria-hidden="true">
          <i className="fa-solid fa-robot" />
        </span>
        <div className="tour-body">
          <b className="tour-title">{step.title}</b>
          <p className="tour-text">{step.text}</p>
          <div className="tour-foot">
            <span className="tour-dots" aria-label={`Passo ${index + 1} de ${steps.length}`}>
              {steps.map((_, i) => (
                <i key={i} className={i === index ? 'on' : undefined} />
              ))}
            </span>
            <div className="tour-actions">
              <PoButton type="button" className="tour-skip" onClick={finish}>
                Pular
              </PoButton>
              {index > 0 && (
                <PoButton type="button" className="tour-nav" onClick={() => setIndex(index - 1)}>
                  <i className="fa-solid fa-arrow-left" /> Voltar
                </PoButton>
              )}
              <PoButton
                type="button"
                className="tour-nav primary"
                onClick={() => (last ? finish() : setIndex(index + 1))}
              >
                {last ? 'Concluir' : 'Avançar'} {!last && <i className="fa-solid fa-arrow-right" />}
              </PoButton>
            </div>
          </div>
        </div>
      </div>
    </div>
  )
}

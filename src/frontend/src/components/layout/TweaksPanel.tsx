import { PoButton, PoButtonGroup } from '../po/Controls'
// TweaksPanel.tsx — painel flutuante de customizacao (cor/tema/densidade/badge).
// Versao enxuta self-contained (persiste via useTweaks/localStorage), sem o
// protocolo de "edit mode" do editor de prototipos do template original.
import { useState } from 'react'
import { PRIMARY_PRESETS, type Tweaks } from '../../hooks/useTweaks'

type SetTweak = <K extends keyof Tweaks>(key: K, value: Tweaks[K]) => void

const PRIMARIES = Object.keys(PRIMARY_PRESETS)
const DENSITIES: Tweaks['density'][] = ['compact', 'regular', 'comfy']
const WF_STYLES: Tweaks['wfStyle'][] = ['soft', 'solid', 'outline']

function Seg<T extends string>({ label, value, options, onChange }: { label: string; value: T; options: T[]; onChange: (v: T) => void }) {
  return (
    <PoButtonGroup className="twk-seg" aria-label={label}>
      {options.map((o) => (
        <PoButton key={o} type="button" className={o === value ? 'on' : ''} aria-pressed={o === value} onClick={() => onChange(o)}>
          {o}
        </PoButton>
      ))}
    </PoButtonGroup>
  )
}

export function TweaksPanel({ tweaks, setTweak }: { tweaks: Tweaks; setTweak: SetTweak }) {
  const [open, setOpen] = useState(false)

  if (!open) {
    return (
      <PoButton className="twk-fab" title="Customizar aparência" onClick={() => setOpen(true)}>
        <i className="fa-solid fa-sliders"></i>
      </PoButton>
    )
  }

  return (
    <div className="twk-panel">
      <div className="twk-hd">
        <b>Personalização</b>
        <PoButton className="twk-x" aria-label="Fechar" onClick={() => setOpen(false)}>
          ✕
        </PoButton>
      </div>
      <div className="twk-body">
        <div className="twk-sect">Marca</div>
        <div className="twk-row">
          <div className="twk-lbl">
            <span>Cor primária</span>
          </div>
          <div className="twk-chips">
            {PRIMARIES.map((c) => (
              <PoButton
                key={c}
                type="button"
                className="twk-chip"
                data-on={tweaks.primary === c ? '1' : '0'}
                style={{ background: c }}
                aria-label={c}
                onClick={() => setTweak('primary', c)}
              />
            ))}
          </div>
        </div>
        <div className="twk-row">
          <div className="twk-lbl">
            <span>Estilo da etiqueta de workflow</span>
          </div>
          <Seg label="Estilo da etiqueta de workflow" value={tweaks.wfStyle} options={WF_STYLES} onChange={(v) => setTweak('wfStyle', v)} />
        </div>

        <div className="twk-sect">Aparência</div>
        <div className="twk-row twk-row-h">
          <div className="twk-lbl">
            <span>Tema escuro</span>
          </div>
          <PoButton type="button" className="twk-toggle" data-on={tweaks.dark ? '1' : '0'} role="switch" aria-label="Tema escuro" aria-checked={tweaks.dark} onClick={() => setTweak('dark', !tweaks.dark)}>
            <i />
          </PoButton>
        </div>
        <div className="twk-row">
          <div className="twk-lbl">
            <span>Densidade</span>
          </div>
          <Seg label="Densidade" value={tweaks.density} options={DENSITIES} onChange={(v) => setTweak('density', v)} />
        </div>
      </div>
    </div>
  )
}

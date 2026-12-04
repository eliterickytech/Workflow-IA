import { PoBreadcrumb, PoButton } from '../../components/po/Controls'
import { PoTextField } from '../../components/po/Field'
import { useEffect, useState } from 'react'
import { Panel } from '../../components/widgets/Widgets'
import { BackButton } from '../../components/widgets/BackButton'
import { useToast } from '../../components/feedback/Feedback'
import {
  unitLabel,
  useEstimationRule,
  useUpdateEstimationRule,
  type EstimationUnit,
} from '../../hooks/useEstimationRule'
import { useAuth } from '../../lib/auth'

const UNIT_OPTIONS: Array<{ value: EstimationUnit; label: string; hint: string }> = [
  { value: 'points', label: 'Pontos (Fibonacci)', hint: 'Story point puro — sem conversão para tempo. Cada atividade recebe um número da sequência de Fibonacci (1, 2, 3, 5, 8, 13, 21…).' },
  { value: 'hours',  label: 'Horas', hint: '1 ponto vale N horas. Útil para times que cronometram entregas.' },
  { value: 'days',   label: 'Dias', hint: '1 ponto vale N dias. Padrão das equipes de Operações.' },
]

interface Props {
  onBack: () => void
}

export function EstimationRuleSettings({ onBack }: Props) {
  const { isAdmin } = useAuth()
  const { data, isLoading, isError } = useEstimationRule()
  const update = useUpdateEstimationRule()
  const toast = useToast()

  const [unit, setUnit] = useState<EstimationUnit>('days')
  const [hoursPerPoint, setHoursPerPoint] = useState<number>(8)
  const [daysPerPoint, setDaysPerPoint] = useState<number>(1)
  const [dirty, setDirty] = useState(false)
  const [savedAt, setSavedAt] = useState<string | null>(null)

  useEffect(() => {
    if (data) {
      setUnit(data.unit)
      setHoursPerPoint(data.hoursPerPoint)
      setDaysPerPoint(data.daysPerPoint)
      setDirty(false)
    }
  }, [data])

  const handleSave = async () => {
    try {
      const r = await update.mutateAsync({ unit, hoursPerPoint, daysPerPoint })
      setSavedAt(r.updatedAt)
      setDirty(false)
      toast.success('Configurações salvas', 'A regra de estimativa foi salva.')
    } catch {
      toast.error('Falha ao salvar', 'Verifique os dados e tente novamente.')
    }
  }

  const onChangeUnit = (v: EstimationUnit) => { setUnit(v); setDirty(true) }
  const onChangeHours = (v: number) => { setHoursPerPoint(v); setDirty(true) }
  const onChangeDays = (v: number) => { setDaysPerPoint(v); setDirty(true) }

  const currentHint = UNIT_OPTIONS.find((o) => o.value === unit)?.hint ?? ''

  // Pré-visualização: "1 ponto = X horas / Y dias"
  const previewValue = unit === 'hours' ? `${hoursPerPoint} h`
                     : unit === 'days'  ? `${daysPerPoint} dia${daysPerPoint === 1 ? '' : 's'}`
                     : '1 ponto (sem conversão)'

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Sistema</li>
          <li className="u-pointer" onClick={onBack}>Configuração de sistema</li>
          <li>Regra de estimativa</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Regra de estimativa</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <BackButton label="Voltar" />
            {isAdmin && (
              <PoButton
                type="button"
                className="btn-mini brand"
                onClick={handleSave}
                disabled={!dirty || update.isPending || isLoading}
              >
                {update.isPending
                  ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
                  : <><i className="fa-solid fa-check"></i> Salvar</>}
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <Panel
        title="Unidade do story point"
        sub={data ? `· atualizado em ${new Date(savedAt ?? data.updatedAt).toLocaleString('pt-BR')}` : undefined}
      >
        {isLoading && <div className="u-empty-cell">Carregando…</div>}
        {isError && (
          <div className="u-empty-cell u-t-failed">
            Não foi possível carregar a regra. A API está no ar?
          </div>
        )}
        {!isLoading && !isError && (
          <div className="u-col u-gap-14">
            <div className="u-col u-gap-6">
              <label className="form-label">O que 1 story point representa?</label>
              <div className="u-row u-wrap u-gap-8">
                {UNIT_OPTIONS.map((opt) => {
                  const selected = unit === opt.value
                  return (
                    <PoButton
                      key={opt.value}
                      type="button"
                      onClick={() => onChangeUnit(opt.value)}
                      className={`chip${selected ? ' chip-on' : ''}`}
                    >
                      {selected && <i className="fa-solid fa-check"></i>}
                      {opt.label}
                    </PoButton>
                  )
                })}
              </div>
              {currentHint && <small className="muted u-fs-12">{currentHint}</small>}
            </div>

            {unit === 'hours' && (
                <PoTextField
                  label="Horas por ponto"
                  fieldClassName="u-maxw-280"
                  type="number"
                  className="form-input"
                  min={0.1}
                  step={0.5}
                  value={hoursPerPoint}
                  onChange={(e) => onChangeHours(Number(e.target.value))}
                />
            )}

            {unit === 'days' && (
                <PoTextField
                  label="Dias por ponto"
                  fieldClassName="u-maxw-280"
                  type="number"
                  className="form-input"
                  min={0.1}
                  step={0.5}
                  value={daysPerPoint}
                  onChange={(e) => onChangeDays(Number(e.target.value))}
                />
            )}

            <div className="modal-warn u-fs-12">
              <i className="fa-solid fa-circle-info"></i>&nbsp;
              <b>Pré-visualização:</b> 1 ponto = <b>{previewValue}</b>.{' '}
              Atividades novas serão cadastradas em <b>{unitLabel(unit)}</b>.
            </div>
          </div>
        )}
      </Panel>
    </div>
  )
}

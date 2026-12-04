import { PoBreadcrumb, PoButton, PoInput } from '../../components/po/Controls'
import { PoTextField } from '../../components/po/Field'
import { useEffect, useState } from 'react'
import { Panel } from '../../components/widgets/Widgets'
import { BackButton } from '../../components/widgets/BackButton'
import { useToast } from '../../components/feedback/Feedback'
import { useRoiSettings, useUpdateRoiSettings } from '../../hooks/useRoiSettings'
import { useAuth } from '../../lib/auth'

interface Props {
  onBack: () => void
}

interface Row { key: string; value: number }

/** Configurações de ROI (custo-hora + baseline de horas manuais por workflow),
 *  do projeto do usuário. Usada no indicador de ROI do painel executivo. */
export function RoiSettings({ onBack }: Props) {
  const { isAdmin } = useAuth()
  const { data, isLoading, isError } = useRoiSettings()
  const update = useUpdateRoiSettings()
  const toast = useToast()

  const [hourlyRate, setHourlyRate] = useState<number>(0)
  const [rows, setRows] = useState<Row[]>([])
  const [dirty, setDirty] = useState(false)
  const [savedAt, setSavedAt] = useState<string | null>(null)

  useEffect(() => {
    if (data) {
      setHourlyRate(data.hourlyRateUsd)
      setRows(Object.entries(data.manualHoursPerWorkflow ?? {}).map(([key, value]) => ({ key, value })))
      setDirty(false)
    }
  }, [data])

  const setRow = (i: number, patch: Partial<Row>) => {
    setRows((prev) => prev.map((r, idx) => (idx === i ? { ...r, ...patch } : r)))
    setDirty(true)
  }
  const addRow = () => { setRows((prev) => [...prev, { key: '', value: 0 }]); setDirty(true) }
  const removeRow = (i: number) => { setRows((prev) => prev.filter((_, idx) => idx !== i)); setDirty(true) }

  const handleSave = async () => {
    const dict: Record<string, number> = {}
    for (const { key, value } of rows) {
      const k = key.trim().toLowerCase()
      if (k) dict[k] = value
    }
    try {
      const r = await update.mutateAsync({ hourlyRateUsd: hourlyRate, manualHoursPerWorkflow: dict })
      setSavedAt(r.updatedAt)
      setDirty(false)
      toast.success('Configurações salvas', 'As configurações de ROI foram salvas.')
    } catch {
      toast.error('Falha ao salvar', 'Verifique os dados e tente novamente.')
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Sistema</li>
          <li className="u-pointer" onClick={onBack}>Configuração de sistema</li>
          <li>Configurações de ROI</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Configurações de ROI</h1>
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
        title="Custo e baseline manual"
        sub={data ? `· atualizado em ${new Date(savedAt ?? data.updatedAt).toLocaleString('pt-BR')}` : undefined}
      >
        {isLoading && <div className="u-empty-cell">Carregando…</div>}
        {isError && (
          <div className="u-empty-cell u-t-failed">
            Não foi possível carregar as configurações de ROI. A API está no ar?
          </div>
        )}
        {!isLoading && !isError && (
          <div className="u-col u-gap-14">
              <PoTextField
                label="Custo-hora do desenvolvedor (USD)"
                fieldClassName="u-maxw-280"
                type="number"
                className="form-input"
                min={0}
                step={1}
                value={hourlyRate}
                onChange={(e) => { setHourlyRate(Number(e.target.value)); setDirty(true) }}
              />

            <div className="u-col u-gap-6">
              <label className="form-label">Baseline de horas manuais por workflow</label>
              <small className="muted u-fs-12">
                Quantas horas um humano levaria em cada tipo de workflow — usado no cálculo de ROI do painel executivo.
              </small>
              {rows.map((r, i) => (
                <div key={i} className="u-row u-items-center u-gap-8">
                  <PoInput
                    className="form-input mono"
                    style={{ flex: '0 0 220px' }}
                    placeholder="workflow (ex.: basic)"
                    value={r.key}
                    onChange={(e) => setRow(i, { key: e.target.value })}
                  />
                  <PoInput
                    type="number"
                    className="form-input"
                    style={{ width: 120 }}
                    min={0}
                    step={1}
                    value={r.value}
                    onChange={(e) => setRow(i, { value: Number(e.target.value) })}
                  />
                  <span className="muted u-fs-12">h</span>
                  <PoButton type="button" className="btn-mini ghost" title="Remover" onClick={() => removeRow(i)}>
                    <i className="fa-solid fa-trash"></i>
                  </PoButton>
                </div>
              ))}
              <PoButton type="button" className="btn-mini ghost" onClick={addRow} style={{ alignSelf: 'flex-start' }}>
                <i className="fa-solid fa-plus"></i> Adicionar workflow
              </PoButton>
            </div>
          </div>
        )}
      </Panel>
    </div>
  )
}

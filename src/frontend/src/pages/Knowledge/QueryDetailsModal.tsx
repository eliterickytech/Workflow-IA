import { PoButton } from '../../components/po/Controls'
import { useState } from 'react'
import { Modal } from '../../components/ui/Modal'
import type { KnowledgeQueryDto } from '../../types/api'

type Props = {
  queries: KnowledgeQueryDto[]
  onClose: () => void
}

/** Indenta um JSON; devolve `null` quando não é parseável. */
function indent(json: string | null | undefined, pad: string): string | null {
  if (!json?.trim()) return null
  try {
    return JSON.stringify(JSON.parse(json), null, 2)
      .split('\n')
      .map((line, i) => (i === 0 ? line : `${pad}${line}`))
      .join('\n')
  } catch {
    return null
  }
}

/**
 * Reescreve a consulta com os blocos JSON indentados.
 *
 * O backend devolve `mongoShell` em uma linha só — bom para colar, ruim para ler.
 * Aqui cada parte é reindentada, e **todas as partes aparecem**: filtro, projeção,
 * ordenação e limite. Omitir qualquer uma faria a consulta exibida diferir da que
 * rodou, que é pior do que não mostrar nada.
 *
 * Se algum bloco não for JSON parseável, cai na forma original inteira — melhor
 * mostrar feio do que mostrar uma consulta que não foi a executada.
 */
function prettyQuery(query: KnowledgeQueryDto): string {
  if (query.operation === 'list_collections') return query.mongoShell

  const filter = indent(query.filterJson, '  ') ?? '{}'

  if (query.operation !== 'find') {
    return `db.${query.collection}.countDocuments(\n  ${filter}\n)`
  }

  const projection = indent(query.projectionJson, '  ')
  const sort = indent(query.sortJson, '  ')

  let text = `db.${query.collection}.find(\n  ${filter}`
  if (projection) text += `,\n  ${projection}`
  text += '\n)'
  if (sort) text += `\n  .sort(${sort})`
  if (query.limit) text += `\n  .limit(${query.limit})`

  return text
}

/**
 * Versão em aggregate que reproduz a tabela COM o texto do status.
 *
 * A tela troca o número pelo nome do enum, mas o `find` executado devolve o número —
 * então a consulta exibida e o resultado exibido não batem, e o usuário não consegue
 * chegar no mesmo lugar colando a query. Este bloco fecha essa lacuna: é um pipeline
 * que aplica o mesmo de/para no próprio Mongo.
 *
 * Fica SEPARADO da consulta executada de propósito. Substituir uma pela outra faria a
 * tela mostrar como executada uma consulta que nunca rodou.
 */
function translatedAggregate(query: KnowledgeQueryDto): string | null {
  const translations = query.translations
  if (!translations || Object.keys(translations).length === 0 || query.operation !== 'find') return null

  const stages: string[] = [`  { $match: ${query.filterJson?.trim() || '{}'} }`]
  if (query.sortJson?.trim()) stages.push(`  { $sort: ${query.sortJson} }`)
  if (query.limit) stages.push(`  { $limit: ${query.limit} }`)

  const fields: string[] = []
  const projected = safeParse(query.projectionJson)

  for (const field of Object.keys(projected ?? {})) {
    if (!translations[field]) fields.push(`      ${JSON.stringify(field)}: 1`)
  }

  for (const [column, map] of Object.entries(translations)) {
    const branches = Object.entries(map)
      .map(([value, label]) => {
        const asNumber = Number(value)
        const compare = Number.isNaN(asNumber) ? JSON.stringify(value) : asNumber
        return `          { case: { $eq: ["$${column}", ${compare}] }, then: ${JSON.stringify(label)} }`
      })
      .join(',\n')

    fields.push(
      `      ${JSON.stringify(column)}: {\n        $switch: {\n          branches: [\n${branches}\n          ],\n` +
        `          default: { $toString: "$${column}" }\n        }\n      }`,
    )
  }

  stages.push(`  { $project: {\n${fields.join(',\n')}\n    }\n  }`)

  return `db.${query.collection}.aggregate([\n${stages.join(',\n')}\n])`
}

function safeParse(json: string | null | undefined): Record<string, unknown> | null {
  if (!json?.trim()) return null
  try {
    return JSON.parse(json) as Record<string, unknown>
  } catch {
    return null
  }
}

/**
 * "Veja a consulta" — mostra o que foi de fato executado no banco (RIC-229).
 *
 * Existe porque no modo `Base de dados` o usuário recebe um número e não teria como
 * conferir de onde ele saiu. A diferença entre 21 e 19 é o filtro `Active`, e sem ver
 * a consulta essa diferença fica invisível.
 */
export function QueryDetailsModal({ queries, onClose }: Props) {
  const [copied, setCopied] = useState<number | null>(null)

  const copy = async (text: string, index: number) => {
    try {
      await navigator.clipboard.writeText(text)
      setCopied(index)
      setTimeout(() => setCopied(null), 1600)
    } catch {
      setCopied(null)
    }
  }

  // O banco vem no topo: com 27 tenants no cluster, saber contra qual base a
  // pergunta foi respondida é o que separa confiar de não confiar no número.
  const database = queries[0]?.database ?? ''

  return (
    <Modal title="Consulta executada" icon="fa-database" width="w-640" onClose={onClose}>
      {database && (
        <div className="kqa-modal-db">
          <span className="kqa-modal-db-label">Base de dados</span>
          <code>{database}</code>
        </div>
      )}

      {queries.map((q, i) => {
        const pretty = prettyQuery(q)
        const aggregate = translatedAggregate(q)
        return (
          <div key={i} className={`kqa-query${q.outcome === 'erro' ? ' erro' : ''}`}>
            <div className="kqa-query-head">
              <span className="kqa-query-step">{queries.length > 1 ? `${i + 1}.` : ''}</span>
              <span className="kqa-query-outcome">
                {q.outcome === 'erro' ? (
                  <>
                    <i className="fa-solid fa-triangle-exclamation"></i> falhou
                  </>
                ) : (
                  q.outcome
                )}
              </span>
              <PoButton type="button" className="btn-mini" onClick={() => copy(pretty, i)}>
                <i className={`fa-solid ${copied === i ? 'fa-check' : 'fa-copy'}`}></i>
                {copied === i ? ' Copiado' : ' Copiar'}
              </PoButton>
            </div>
            <pre className="kqa-query-code">{pretty}</pre>

            {aggregate && (
              <>
                <div className="kqa-query-head kqa-query-alt">
                  <span className="kqa-query-outcome">Mesma consulta com o status por extenso</span>
                  <PoButton type="button" className="btn-mini" onClick={() => copy(aggregate, 1000 + i)}>
                    <i className={`fa-solid ${copied === 1000 + i ? 'fa-check' : 'fa-copy'}`}></i>
                    {copied === 1000 + i ? ' Copiado' : ' Copiar'}
                  </PoButton>
                </div>
                <pre className="kqa-query-code">{aggregate}</pre>
              </>
            )}
          </div>
        )
      })}

      <div className="kqa-modal-foot">Cole no mongosh ou no Studio 3T para conferir o número por conta própria.</div>
    </Modal>
  )
}

import { cloneElement, useId, useState, type ComponentPropsWithRef, type ReactNode } from 'react'
import { elements, normalized, textOf, type NodeElement } from './content'

const collator = new Intl.Collator('pt-BR', { numeric: true, sensitivity: 'base' })

function sortValue(cell?: NodeElement): string | number {
  if (!cell) return ''
  const explicit = cell.props['data-sort-value']
  if (typeof explicit === 'number' || typeof explicit === 'string') return explicit
  const text = textOf(cell.props.children)
  const date = text.match(/^(\d{2})\/(\d{2})\/(\d{4})(.*)$/)
  if (date) return `${date[3]}-${date[2]}-${date[1]}${date[4]}`
  const number = text
    .replace(/^(R\$|\$)\s*/, '')
    .replace(/%$/, '')
    .trim()
  if (/^-?\d[\d.,]*$/.test(number))
    return Number(
      number.includes(',')
        ? number.replaceAll('.', '').replace(',', '.')
        : /^-?\d{1,3}(\.\d{3})+$/.test(number)
          ? number.replaceAll('.', '')
          : number,
    )
  return text
}

/** Ordena e filtra somente as linhas recebidas; a paginacao do servidor continua na tela. */
export function PoTable({ children, className = '', ...props }: ComponentPropsWithRef<'table'>) {
  const [sort, setSort] = useState<{ index: number; direction: 1 | -1 } | null>(null)
  const [query, setQuery] = useState('')
  const [hidden, setHidden] = useState<number[]>([])
  const [tools, setTools] = useState(false)
  const [striped, setStriped] = useState(false)
  const [compact, setCompact] = useState(false)
  const id = useId()
  const sections = elements(children)
  const head = sections.find((section) => section.type === 'thead')
  const headerRows = head ? elements(head.props.children) : []
  const headerRow =
    headerRows.length === 1 && headerRows[0].type === 'tr' ? headerRows[0] : undefined
  const headers = headerRow ? elements(headerRow.props.children) : []
  const bodies = sections.filter((section) => section.type === 'tbody')
  const body = bodies.length === 1 ? bodies[0] : undefined
  const rows = body ? elements(body.props.children) : []
  const safe =
    !!headers.length &&
    headers.every((header) => !header.props.colSpan && !header.props.rowSpan) &&
    !!rows.length &&
    rows.every(
      (row) =>
        row.type === 'tr' &&
        elements(row.props.children).length === headers.length &&
        elements(row.props.children).every((cell) => !cell.props.colSpan && !cell.props.rowSpan),
    )
  const activeHidden = safe ? hidden.filter((index) => index < headers.length) : []
  let visibleRows = rows
  if (safe) {
    visibleRows = rows.filter(
      (row) => !query || normalized(textOf(row.props.children)).includes(normalized(query)),
    )
    if (sort)
      visibleRows = [...visibleRows].sort((a, b) => {
        const left = sortValue(elements(a.props.children)[sort.index])
        const right = sortValue(elements(b.props.children)[sort.index])
        return (
          (typeof left === 'number' && typeof right === 'number'
            ? left - right
            : collator.compare(String(left), String(right))) * sort.direction
        )
      })
  }
  const filterCells = (row: NodeElement) =>
    cloneElement(row, {
      children: elements(row.props.children).map((cell, index) =>
        cloneElement(cell, { hidden: activeHidden.includes(index) }),
      ),
    })
  const header =
    head &&
    headerRow &&
    cloneElement(head, {
      children: cloneElement(headerRow, {
        children: headers.map((cell, index) => {
          const label = textOf(cell.props.children)
          const sortable =
            safe &&
            rows.length > 1 &&
            !!label &&
            !/^(ações|ação|selecionar)$/i.test(label) &&
            !cell.props.onClick &&
            elements(cell.props.children).every(
              (child) =>
                child.type !== 'button' &&
                child.type !== 'input' &&
                child.type !== 'a' &&
                !child.props.onClick &&
                child.props.type !== 'checkbox',
            )
          return cloneElement(cell, {
            hidden: activeHidden.includes(index),
            'aria-sort':
              sortable && sort?.index === index
                ? sort.direction === 1
                  ? 'ascending'
                  : 'descending'
                : undefined,
            children: sortable ? (
              <button
                type="button"
                className="po-table-sort"
                aria-label={`Ordenar por ${label}`}
                title="Ordenar as linhas desta página"
                onClick={() =>
                  setSort((previous) => ({
                    index,
                    direction: previous?.index === index && previous.direction === 1 ? -1 : 1,
                  }))
                }
              >
                {cell.props.children}
                <i
                  className={`fa-solid ${sort?.index === index ? (sort.direction === 1 ? 'fa-arrow-up-short-wide' : 'fa-arrow-down-wide-short') : 'fa-sort'}`}
                  aria-hidden="true"
                />
              </button>
            ) : (
              cell.props.children
            ),
          })
        }),
      }),
    })
  const content: ReactNode = sections.map((section) => {
    if (section === head && header) return header
    if (section !== body || !safe) return section
    return cloneElement(section, {
      children: visibleRows.length ? (
        visibleRows.map(filterCells)
      ) : (
        <tr>
          <td colSpan={headers.length - activeHidden.length} className="u-empty-cell">
            Nenhuma linha corresponde ao filtro desta página.
          </td>
        </tr>
      ),
    })
  })
  return (
    <div
      className={`po-table-region${compact ? ' po-table-compact' : ''}${striped ? ' po-table-striped' : ''}`}
    >
      {safe && rows.length > 1 && (
        <div className="po-table-toolbar">
          <span aria-live="polite">
            {visibleRows.length} {visibleRows.length === 1 ? 'linha exibida' : 'linhas exibidas'}
          </span>
          <button
            type="button"
            className="po-button"
            aria-expanded={tools}
            aria-controls={id}
            onClick={() => setTools(!tools)}
          >
            <i className="fa-solid fa-sliders" aria-hidden="true" /> Configurar tabela
          </button>
        </div>
      )}
      {safe && tools && (
        <div id={id} className="po-table-tools">
          <label>
            Filtrar linhas desta página
            <input
              className="po-input"
              type="search"
              value={query}
              onChange={(event) => setQuery(event.target.value)}
            />
          </label>
          <fieldset>
            <legend>Colunas visíveis</legend>
            {headers.map((column, index) => (
              <label key={index}>
                <input
                  type="checkbox"
                  checked={!activeHidden.includes(index)}
                  disabled={
                    !activeHidden.includes(index) && activeHidden.length === headers.length - 1
                  }
                  onChange={() =>
                    setHidden((previous) =>
                      previous.includes(index)
                        ? previous.filter((value) => value !== index)
                        : [...previous, index],
                    )
                  }
                />
                {textOf(column.props.children) || `Coluna ${index + 1}`}
              </label>
            ))}
          </fieldset>
          <label>
            <input
              type="checkbox"
              checked={striped}
              onChange={(event) => setStriped(event.target.checked)}
            />
            Linhas alternadas
          </label>
          <label>
            <input
              type="checkbox"
              checked={compact}
              onChange={(event) => setCompact(event.target.checked)}
            />
            Densidade compacta
          </label>
        </div>
      )}
      <div
        className="po-table-scroll"
        tabIndex={0}
        role="region"
        aria-label={props['aria-label'] ?? 'Conteúdo da tabela'}
      >
        <table {...props} className={`po-table ${className}`}>
          {content}
        </table>
      </div>
    </div>
  )
}

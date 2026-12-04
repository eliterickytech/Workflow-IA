import {
  cloneElement,
  useId,
  useRef,
  useState,
  type ComponentPropsWithRef,
  type HTMLAttributes,
} from 'react'
import { Link } from 'react-router-dom'
import { decorativeIcons, elements, normalized, textOf } from './content'
import { Popover } from './Popover'

export function PoButton({
  className = '',
  loading = false,
  children,
  disabled,
  ...props
}: ComponentPropsWithRef<'button'> & { loading?: boolean }) {
  return (
    <button
      {...props}
      className={`po-button ${className}`}
      disabled={disabled || loading}
      aria-busy={loading || props['aria-busy']}
      aria-label={props['aria-label'] ?? (textOf(children) ? undefined : props.title)}
    >
      {loading && <i className="fa-solid fa-spinner fa-spin" aria-hidden="true" />}
      {decorativeIcons(children)}
    </button>
  )
}

export function PoInput({ className = '', ...props }: ComponentPropsWithRef<'input'>) {
  return <input {...props} className={`po-input ${className}`} />
}

export function PoCheckbox({
  className = '',
  indeterminate,
  ref,
  ...props
}: ComponentPropsWithRef<'input'> & { indeterminate?: boolean }) {
  return (
    <input
      {...props}
      type={props.type ?? 'checkbox'}
      className={`po-checkbox ${className}`}
      aria-checked={indeterminate ? 'mixed' : props['aria-checked']}
      ref={(node) => {
        if (node) node.indeterminate = !!indeterminate
        if (typeof ref === 'function') ref(node)
        else if (ref) ref.current = node
      }}
    />
  )
}

export function PoTextarea({ className = '', ...props }: ComponentPropsWithRef<'textarea'>) {
  return <textarea {...props} className={`po-input po-textarea ${className}`} />
}

export function PoSelect({
  children,
  className = '',
  ref,
  searchLabel,
  ...props
}: ComponentPropsWithRef<'select'> & { searchLabel?: string }) {
  const anchor = useRef<HTMLSpanElement>(null)
  const select = useRef<HTMLSelectElement>(null)
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [selection, setSelection] = useState('')
  const id = useId()
  const searchable = !props.multiple && !props.size
  const block = /(?:^|\s)(?:ctl|form-input)(?:\s|$)/.test(className)
  const options = elements(children)
    .flatMap((option) =>
      option.type === 'optgroup'
        ? elements(option.props.children).map((child) => ({
            ...child,
            props: { ...child.props, disabled: child.props.disabled || option.props.disabled },
          }))
        : [option],
    )
    .filter((option) => option.type === 'option')
  const matches = options.filter((option) =>
    normalized(textOf(option.props.children)).includes(normalized(query)),
  )
  const close = () => {
    setOpen(false)
    setQuery('')
  }
  const choose = (value: string) => {
    if (!select.current || props.disabled) return
    select.current.value = value
    select.current.dispatchEvent(new Event('change', { bubbles: true }))
    close()
    select.current.focus()
  }
  return (
    <span
      className={`po-select-wrap${block ? ' po-select-block' : ''}${searchable ? ' po-select-searchable' : ''}`}
      ref={anchor}
    >
      <select
        {...props}
        className={`po-select ${className}`}
        ref={(node) => {
          select.current = node
          if (typeof ref === 'function') ref(node)
          else if (ref) ref.current = node
        }}
      >
        {children}
      </select>
      {searchable && (
        <button
          type="button"
          className="po-select-search"
          disabled={props.disabled}
          aria-label={`Pesquisar opções${searchLabel || props['aria-label'] ? `: ${searchLabel || props['aria-label']}` : ''}`}
          aria-expanded={open}
          aria-controls={open ? id : undefined}
          onClick={() => {
            setSelection(select.current?.value ?? '')
            setOpen(!open)
          }}
        >
          <i className="fa-solid fa-magnifying-glass" aria-hidden="true" />
        </button>
      )}
      {open && (
        <Popover anchor={anchor} onClose={close} className="po-select-popover">
          <input
            type="search"
            aria-label="Pesquisar opções"
            placeholder="Pesquisar opções…"
            className="po-input"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === 'ArrowDown') {
                event.preventDefault()
                event.currentTarget.parentElement
                  ?.querySelector<HTMLElement>('[role="option"]:not(:disabled)')
                  ?.focus()
              }
            }}
          />
          <div
            id={id}
            role="listbox"
            aria-label="Opções"
            className="po-options"
            onKeyDown={(event) => {
              const items = Array.from(
                event.currentTarget.querySelectorAll<HTMLButtonElement>(
                  '[role="option"]:not(:disabled)',
                ),
              )
              const current = items.indexOf(document.activeElement as HTMLButtonElement)
              const next =
                event.key === 'ArrowDown'
                  ? Math.min(current + 1, items.length - 1)
                  : event.key === 'ArrowUp'
                    ? Math.max(current - 1, 0)
                    : event.key === 'Home'
                      ? 0
                      : event.key === 'End'
                        ? items.length - 1
                        : -1
              if (next >= 0) {
                event.preventDefault()
                items[next]?.focus()
              }
            }}
          >
            {matches.map((option, index) => {
              const value = String(option.props.value ?? textOf(option.props.children))
              return (
                <button
                  key={`${value}-${index}`}
                  type="button"
                  role="option"
                  aria-selected={selection === value}
                  disabled={!!option.props.disabled}
                  onClick={() => choose(value)}
                >
                  {option.props.children}
                  <i className="fa-solid fa-check" aria-hidden="true" />
                </button>
              )
            })}
            {!matches.length && <p role="status">Nenhuma opção encontrada.</p>}
          </div>
        </Popover>
      )}
    </span>
  )
}

export function PoBadge({
  children,
  className = '',
  max,
  onRemove,
  ...props
}: HTMLAttributes<HTMLSpanElement> & { max?: number; onRemove?: () => void }) {
  const label = textOf(children)
  return (
    <span
      {...props}
      className={`po-badge ${className}`}
      title={
        props.title ??
        (label.length > 24 || (typeof children === 'number' && max != null && children > max)
          ? label
          : undefined)
      }
    >
      {typeof children === 'number' && max != null && children > max ? `${max}+` : children}
      {onRemove && (
        <button type="button" aria-label={`Remover ${label}`} onClick={onRemove}>
          <i className="fa-solid fa-xmark" aria-hidden="true" />
        </button>
      )}
    </span>
  )
}

export function PoBreadcrumb({
  children,
  className = 'crumb',
  ...props
}: HTMLAttributes<HTMLUListElement>) {
  const items = elements(children)
  return (
    <nav aria-label="Caminho de navegação">
      <ul {...props} className={className}>
        {items.map((item, index) =>
          cloneElement(item, {
            'aria-current': index === items.length - 1 ? 'page' : undefined,
            children:
              index < items.length - 1 &&
              ['Orchestrator', 'Dashboard', 'Início', 'Painel'].includes(
                textOf(item.props.children),
              ) ? (
                <Link to="/">{item.props.children}</Link>
              ) : (
                item.props.children
              ),
          }),
        )}
      </ul>
    </nav>
  )
}

export function PoButtonGroup({
  children,
  className = '',
  onKeyDown,
  ...props
}: HTMLAttributes<HTMLDivElement>) {
  return (
    <div
      {...props}
      role={props.role ?? 'group'}
      className={`po-button-group ${className}`}
      onKeyDown={(event) => {
        onKeyDown?.(event)
        if (
          event.defaultPrevented ||
          !['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)
        )
          return
        const buttons = Array.from(
          event.currentTarget.querySelectorAll<HTMLElement>(
            'button:not(:disabled),a[href],[role="tab"]',
          ),
        )
        const current = buttons.indexOf(document.activeElement as HTMLElement)
        const next =
          event.key === 'Home'
            ? 0
            : event.key === 'End'
              ? buttons.length - 1
              : (current + (event.key === 'ArrowRight' ? 1 : -1) + buttons.length) % buttons.length
        if (buttons[next]) {
          event.preventDefault()
          buttons[next].focus()
          if (props.role === 'tablist') buttons[next].click()
        }
      }}
    >
      {children}
    </div>
  )
}

export function PoTabs({ children, className = '', ...props }: HTMLAttributes<HTMLDivElement>) {
  const items = elements(children)
  const active = items.findIndex(
    (item) =>
      item.props['aria-selected'] === true ||
      /(^|\s)(active|on|selected)(\s|$)/.test(String(item.props.className ?? '')),
  )
  return (
    <PoButtonGroup {...props} role="tablist" className={`po-tabs ${className}`}>
      {items.map((item, index) =>
        cloneElement(item, {
          role: 'tab',
          'aria-selected': index === Math.max(0, active),
          tabIndex: index === Math.max(0, active) ? 0 : -1,
          onKeyDown:
            item.type === 'a'
              ? (event: React.KeyboardEvent<HTMLElement>) => {
                  if (event.key === 'Enter' || event.key === ' ') {
                    event.preventDefault()
                    event.currentTarget.click()
                  }
                }
              : item.props.onKeyDown,
        }),
      )}
    </PoButtonGroup>
  )
}

export function PoDateRange({
  from,
  to,
  onChange,
}: {
  from: string
  to: string
  onChange: (value: { from: string; to: string }) => void
}) {
  const presets = useRef<HTMLDetailsElement>(null)
  const change = (value: { from: string; to: string }) => {
    onChange(value)
    if (presets.current) presets.current.open = false
  }
  const preset = (days: number) => {
    const end = new Date()
    const start = new Date()
    start.setDate(start.getDate() - days)
    const date = (value: Date) =>
      `${value.getFullYear()}-${String(value.getMonth() + 1).padStart(2, '0')}-${String(value.getDate()).padStart(2, '0')}`
    change({ from: date(start), to: date(end) })
  }
  return (
    <div className="po-date-range" role="group" aria-label="Intervalo de datas">
      <PoInput
        type="date"
        aria-label="Data inicial"
        value={from}
        max={to || undefined}
        onChange={(event) => onChange({ from: event.target.value, to })}
      />
      <span>até</span>
      <PoInput
        type="date"
        aria-label="Data final"
        value={to}
        min={from || undefined}
        onChange={(event) => onChange({ from, to: event.target.value })}
      />
      <details ref={presets}>
        <summary>Períodos</summary>
        <div>
          <PoButton type="button" onClick={() => preset(7)}>
            Últimos 7 dias
          </PoButton>
          <PoButton type="button" onClick={() => preset(30)}>
            Últimos 30 dias
          </PoButton>
          <PoButton type="button" onClick={() => change({ from: '', to: '' })}>
            Limpar período
          </PoButton>
        </div>
      </details>
    </div>
  )
}

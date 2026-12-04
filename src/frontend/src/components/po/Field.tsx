import { useId, type ComponentPropsWithRef, type ReactNode } from 'react'
import { PoInput, PoSelect, PoTextarea } from './Controls'
import { PoText } from './Text'

interface FieldProps {
  label: string
  help?: ReactNode
  error?: string
  fieldClassName?: string
}

/** Label, ajuda e erro associados ao controle nativo, com IDs unicos por instancia. */
function Field({
  label,
  help,
  error,
  id,
  required,
  className,
  children,
}: FieldProps & {
  id: string
  required?: boolean
  className?: string
  children: ReactNode
}) {
  return (
    <div className={`pbo-field ${className ?? ''}`}>
      <label htmlFor={id} className="pbo-field-label">
        {label}
        {required && <span aria-hidden="true"> *</span>}
      </label>
      {children}
      {help && (
        <PoText as="small" variant="small" tone="muted" id={`${id}-help`}>
          {help}
        </PoText>
      )}
      {error && (
        <PoText as="p" variant="small" tone="danger" id={`${id}-error`} role="alert">
          {error}
        </PoText>
      )}
    </div>
  )
}

function describedBy(id: string, help: ReactNode, error: string | undefined, existing?: string) {
  return (
    [existing, help ? `${id}-help` : '', error ? `${id}-error` : ''].filter(Boolean).join(' ') ||
    undefined
  )
}

export function PoTextField({
  label,
  help,
  error,
  fieldClassName,
  id,
  ...props
}: ComponentPropsWithRef<'input'> & FieldProps) {
  const generatedId = useId()
  const controlId = id ?? generatedId
  return (
    <Field
      label={label}
      help={help}
      error={error}
      id={controlId}
      required={props.required}
      className={fieldClassName}
    >
      <PoInput
        {...props}
        id={controlId}
        aria-invalid={error ? true : props['aria-invalid']}
        aria-describedby={describedBy(controlId, help, error, props['aria-describedby'])}
      />
    </Field>
  )
}

export function PoTextareaField({
  label,
  help,
  error,
  fieldClassName,
  id,
  ...props
}: ComponentPropsWithRef<'textarea'> & FieldProps) {
  const generatedId = useId()
  const controlId = id ?? generatedId
  return (
    <Field
      label={label}
      help={help}
      error={error}
      id={controlId}
      required={props.required}
      className={fieldClassName}
    >
      <PoTextarea
        {...props}
        id={controlId}
        aria-invalid={error ? true : props['aria-invalid']}
        aria-describedby={describedBy(controlId, help, error, props['aria-describedby'])}
      />
    </Field>
  )
}

/** Usa as mesmas opcoes, eventos e pesquisa do PoSelect existente. */
export function PoCombo({
  label,
  help,
  error,
  fieldClassName,
  id,
  ...props
}: ComponentPropsWithRef<'select'> & FieldProps) {
  const generatedId = useId()
  const controlId = id ?? generatedId
  return (
    <Field
      label={label}
      help={help}
      error={error}
      id={controlId}
      required={props.required}
      className={fieldClassName}
    >
      <PoSelect
        {...props}
        id={controlId}
        aria-invalid={error ? true : props['aria-invalid']}
        aria-describedby={describedBy(controlId, help, error, props['aria-describedby'])}
        searchLabel={label}
      />
    </Field>
  )
}

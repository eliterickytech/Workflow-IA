import type { HTMLAttributes } from 'react'

export function PoText({
  as: Tag = 'span',
  variant = 'body',
  tone = 'default',
  className = '',
  ...props
}: HTMLAttributes<HTMLElement> & {
  as?: 'span' | 'p' | 'small' | 'h1' | 'h2' | 'h3'
  variant?: 'body' | 'small' | 'large' | 'title' | 'subtitle'
  tone?: 'default' | 'muted' | 'danger' | 'success'
}) {
  return <Tag {...props} className={`pbo-text pbo-text-${variant} pbo-tone-${tone} ${className}`} />
}

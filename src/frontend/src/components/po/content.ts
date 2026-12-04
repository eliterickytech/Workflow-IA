import {
  Children,
  Fragment,
  cloneElement,
  isValidElement,
  type ReactElement,
  type ReactNode,
} from 'react'

export type NodeProps = { children?: ReactNode; [name: string]: unknown }
export type NodeElement = ReactElement<NodeProps>

export function elements(children: ReactNode): NodeElement[] {
  return Children.toArray(children).flatMap((child) => {
    if (!isValidElement<NodeProps>(child)) return []
    return child.type === Fragment ? elements(child.props.children) : [child]
  })
}

export function textOf(node: ReactNode): string {
  return Children.toArray(node)
    .map((child) => {
      if (typeof child === 'string' || typeof child === 'number') return String(child)
      if (!isValidElement<NodeProps>(child)) return ''
      if (child.props['aria-hidden']) return ''
      return (
        textOf(child.props.children) ||
        String(child.props.label ?? child.props.status ?? child.props.wf ?? child.props.value ?? '')
      )
    })
    .join(' ')
    .replace(/\s+/g, ' ')
    .trim()
}

export function normalized(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLocaleLowerCase('pt-BR')
}

export function decorativeIcons(children: ReactNode): ReactNode {
  return Children.map(children, (child) => {
    if (!isValidElement<NodeProps>(child)) return child
    if (child.type === 'i' && /\bfa[bsrl]?[- ]/.test(String(child.props.className ?? '')))
      return cloneElement(child, { 'aria-hidden': true })
    return child.props.children
      ? cloneElement(child, { children: decorativeIcons(child.props.children) })
      : child
  })
}

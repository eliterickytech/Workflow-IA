// Renderer de markdown minimo, sem dependencias. Usado no preview do SKILL.md
// (Skills) e nas respostas do "Pergunte para IA" (RIC-20). Escapa HTML antes de
// aplicar as tags proprias — seguro para dangerouslySetInnerHTML.

export function escapeHtml(s: string): string {
  return s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
}

// ---- Sanitizacao de HTML vindo da LLM (templates ask-ai/result/*.html) ------

/** Tags permitidas na resposta HTML do "Pergunte para IA". */
const ALLOWED_TAGS = new Set([
  'SECTION', 'DIV', 'SPAN', 'H1', 'H2', 'H3', 'H4', 'P', 'UL', 'OL', 'LI',
  'CODE', 'PRE', 'STRONG', 'B', 'EM', 'I', 'SUP', 'BR', 'HR', 'A', 'TABLE',
  'THEAD', 'TBODY', 'TR', 'TH', 'TD',
])

/**
 * Sanitiza HTML gerado pela LLM para exibicao via dangerouslySetInnerHTML:
 * remove cercas de codigo envolvendo o documento, tags fora da whitelist
 * (script/style/iframe... caem inteiras), atributos que nao sejam class
 * (href http(s) permitido em <a>, com target/rel forcados).
 */
export function sanitizeAnswerHtml(raw: string): string {
  // LLMs as vezes embrulham a resposta em ```html ... ```
  const unfenced = raw.trim().replace(/^```(?:html)?\s*\r?\n?/i, '').replace(/\r?\n?```\s*$/, '')
  const doc = new DOMParser().parseFromString(unfenced, 'text/html')

  const sanitizeNode = (el: Element): void => {
    for (const child of Array.from(el.children)) {
      if (!ALLOWED_TAGS.has(child.tagName)) {
        child.remove()
        continue
      }
      for (const attr of Array.from(child.attributes)) {
        if (attr.name === 'class') continue
        if (attr.name === 'href' && child.tagName === 'A' && /^https?:\/\//i.test(attr.value)) continue
        child.removeAttribute(attr.name)
      }
      if (child.tagName === 'A') {
        child.setAttribute('target', '_blank')
        child.setAttribute('rel', 'noreferrer')
      }
      sanitizeNode(child)
    }
  }
  sanitizeNode(doc.body)
  return doc.body.innerHTML
}

/** Heuristica: a resposta veio em HTML (template .html) ou em markdown? */
export function looksLikeHtml(answer: string): boolean {
  return /^\s*(?:```(?:html)?\s*\r?\n?)?\s*<(section|div|h[1-4]|p|ul|ol)\b/i.test(answer)
}

export interface RenderOptions {
  /** Converte citações [n] em chips <sup class="md-cite">n</sup> (Pergunte para IA). */
  citations?: boolean
}

function renderInline(escaped: string, opts?: RenderOptions): string {
  let out = escaped
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
    .replace(/(^|[^*])\*([^*\s][^*]*?)\*(?!\*)/g, '$1<em>$2</em>')
    // links [texto](url) ANTES das citações [n], senão o [n] de link quebraria
    .replace(/\[([^\]]+)\]\(([^)]+)\)/g, '<a href="$2" target="_blank" rel="noreferrer">$1</a>')
  if (opts?.citations) {
    out = out.replace(/\[(\d{1,2})\]/g, '<sup class="md-cite">$1</sup>')
  }
  return out
}

/** Separa o frontmatter YAML simples (--- ... ---) do corpo markdown. */
export function splitFrontmatter(md: string): { fm: [string, string][]; body: string } {
  const m = /^﻿?---\r?\n([\s\S]*?)\r?\n---\r?\n?/.exec(md)
  if (!m) return { fm: [], body: md }
  const fm: [string, string][] = []
  for (const line of m[1].split(/\r?\n/)) {
    const kv = /^([A-Za-z0-9_-]+):\s?(.*)$/.exec(line)
    if (kv) fm.push([kv[1], kv[2]])
  }
  return { fm, body: md.slice(m[0].length) }
}

/**
 * Renderiza o corpo markdown para HTML: headings (h1-h4), listas com marcador
 * e numeradas (linha em branco entre itens NÃO reinicia a lista), TABELAS,
 * code-fence, hr, negrito/italico/inline-code/links e, opcional, citações [n].
 */
export function renderMarkdownBody(md: string, opts?: RenderOptions): string {
  const lines = md.split(/\r?\n/)
  const out: string[] = []
  let inUl = false
  let inOl = false
  let inCode = false
  let codeBuf: string[] = []
  const closeLists = () => {
    if (inUl) { out.push('</ul>'); inUl = false }
    if (inOl) { out.push('</ol>'); inOl = false }
  }

  const isTableRow = (s: string) => /^\|(.+)\|\s*$/.test(s)
  const isTableSep = (s: string) => /^\|?[\s:-]+\|[\s|:-]*$/.test(s) && s.includes('-')
  const splitCells = (s: string) =>
    s.trim().replace(/^\|/, '').replace(/\|$/, '').split('|').map((c) => c.trim())

  /** Proxima linha NAO-VAZIA continua a mesma lista? (nao reiniciar em branco) */
  const nextContinuesList = (idx: number, kind: 'ol' | 'ul'): boolean => {
    for (let j = idx + 1; j < lines.length; j++) {
      const t = lines[j].trim()
      if (t === '') continue
      return kind === 'ol' ? /^\d+[.)]\s+/.test(t) : /^[-*]\s+/.test(t)
    }
    return false
  }

  for (let i = 0; i < lines.length; i++) {
    const raw = lines[i]
    if (/^\s*```/.test(raw)) {
      if (inCode) { out.push('<pre><code>' + escapeHtml(codeBuf.join('\n')) + '</code></pre>'); codeBuf = []; inCode = false }
      else { closeLists(); inCode = true }
      continue
    }
    if (inCode) { codeBuf.push(raw); continue }
    const line = raw.trim()
    if (line === '') {
      // Linha em branco entre itens da MESMA lista nao fecha a lista.
      if (inOl && nextContinuesList(i, 'ol')) continue
      if (inUl && nextContinuesList(i, 'ul')) continue
      closeLists()
      continue
    }
    if (/^(---|\*\*\*|___)$/.test(line)) { closeLists(); out.push('<hr/>'); continue }

    // Tabela: linha | a | b | seguida de separador |---|---|
    if (isTableRow(line) && i + 1 < lines.length && isTableSep(lines[i + 1].trim())) {
      closeLists()
      const headers = splitCells(line)
      out.push('<div class="md-table-wrap"><table class="md-table"><thead><tr>')
      out.push(headers.map((h) => `<th>${renderInline(escapeHtml(h), opts)}</th>`).join(''))
      out.push('</tr></thead><tbody>')
      i++ // pula o separador
      while (i + 1 < lines.length && isTableRow(lines[i + 1].trim())) {
        i++
        const cells = splitCells(lines[i].trim())
        out.push('<tr>' + headers.map((_, c) =>
          `<td>${renderInline(escapeHtml(cells[c] ?? ''), opts)}</td>`).join('') + '</tr>')
      }
      out.push('</tbody></table></div>')
      continue
    }

    const h = /^(#{1,4})\s+(.*)$/.exec(line)
    if (h) { closeLists(); const lvl = h[1].length; out.push(`<h${lvl}>${renderInline(escapeHtml(h[2]), opts)}</h${lvl}>`); continue }
    const oli = /^\d+[.)]\s+(.*)$/.exec(line)
    if (oli) {
      if (inUl) { out.push('</ul>'); inUl = false }
      if (!inOl) { out.push('<ol>'); inOl = true }
      out.push(`<li>${renderInline(escapeHtml(oli[1]), opts)}</li>`)
      continue
    }
    const uli = /^[-*]\s+(.*)$/.exec(line)
    if (uli) {
      if (inOl) { out.push('</ol>'); inOl = false }
      if (!inUl) { out.push('<ul>'); inUl = true }
      // Checkbox de task list: "- [ ] item" / "- [x] item"
      const chk = /^\[( |x|X)\]\s+(.*)$/.exec(uli[1])
      if (chk) {
        const done = chk[1].toLowerCase() === 'x'
        out.push(`<li class="md-task${done ? ' done' : ''}"><i class="fa-${done ? 'solid fa-square-check' : 'regular fa-square'}"></i> ${renderInline(escapeHtml(chk[2]), opts)}</li>`)
      } else {
        out.push(`<li>${renderInline(escapeHtml(uli[1]), opts)}</li>`)
      }
      continue
    }
    closeLists()
    out.push(`<p>${renderInline(escapeHtml(line), opts)}</p>`)
  }
  if (inCode) out.push('<pre><code>' + escapeHtml(codeBuf.join('\n')) + '</code></pre>')
  closeLists()
  return out.join('\n')
}

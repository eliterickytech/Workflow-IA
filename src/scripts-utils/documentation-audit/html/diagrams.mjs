// Geradores de SVG para diagramas que nao sao fluxo linear (o linear e o flowSvg do generate.mjs):
// sequencia em raias (laneSvg) e caixas com setas (boxSvg). Cada SVG tem fundo proprio, por isso le
// igual nos temas claro e escuro do guia. A largura do texto e estimada; texto que nao cabe na caixa
// ou na tela interrompe a geracao, em vez de sair sobreposto.

const FONT = 'Arial,Helvetica,sans-serif'
const C = { ground:'#f1f7fb', ink:'#09394f', text:'#123d53', muted:'#476476', line:'#94bbc9', accent:'#087b96', white:'#ffffff', band:'#e3f5f8', gateFill:'#fff4d6', gateInk:'#7a4f00', gateLine:'#d9a63a' }
const TONES = {
  default:{ fill:'#ffffff', stroke:'#94bbc9', head:'#087b96' },
  portal:{ fill:'#ffffff', stroke:'#7fb3c6', head:'#087b96' },
  server:{ fill:'#eef7ee', stroke:'#8fbf94', head:'#2f6b36' },
  data:{ fill:'#f4effa', stroke:'#b39ad1', head:'#5b3f86' },
  external:{ fill:'#fdf3ea', stroke:'#d9ab7f', head:'#8a4b12' },
  gate:{ fill:'#fff4d6', stroke:'#d9a63a', head:'#7a4f00' },
  muted:{ fill:'#f3f5f7', stroke:'#b7c3cc', head:'#56656f' },
}

const escape = v => String(v ?? '').replace(/[&<>"']/g, c => ({ '&':'&amp;', '<':'&lt;', '>':'&gt;', '"':'&quot;', "'":'&#39;' }[c]))
// Largura media do Arial: 0,56 do corpo para texto comum, 0,6 para negrito. Estimativa conservadora.
export const textWidth = (text, size, bold=false) => [...String(text)].length * size * (bold ? 0.6 : 0.56)
const assert = (ok, message) => { if (!ok) throw new Error('Diagrama: ' + message) }
const text = (x, y, value, { size=14, weight=400, fill=C.text, anchor='start' }={}) =>
  `<text x="${x}" y="${y}" font-family="${FONT}" font-size="${size}"${weight!==400?` font-weight="${weight}"`:''} fill="${fill}"${anchor!=='start'?` text-anchor="${anchor}"`:''}>${escape(value)}</text>`
const marker = id => `<marker id="${id}" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10Z" fill="${C.accent}"/></marker>`
const frame = (width, height, title, subtitle, body, id) => {
  assert(textWidth(title, 25, true) + 42 <= width - 20, `titulo largo demais: ${title}`)
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}" role="img"><title>${escape(title)}</title><defs>${marker(id)}</defs><rect width="${width}" height="${height}" rx="18" fill="${C.ground}"/>${text(42,47,title,{size:25,weight:700,fill:C.ink})}${text(42,76,subtitle,{size:16,fill:C.muted})}${body}</svg>`
}

/**
 * Sequencia em raias. participants: [{ id, label, sub }]. rows: { from, to, label } (from===to e uma
 * acao do proprio participante) ou { section, gate } (faixa que separa fases).
 */
export function laneSvg(title, participants, rows, { subtitle='Diagrama de sequencia gerado das instrucoes do agente; nao e captura de tela', id='seta-raias', colW=190 }={}) {
  const left = 40, top = 100, headH = 58, startY = top + headH + 26, rowH = 40, sectionH = 34
  const width = left * 2 + participants.length * colW
  const x = Object.fromEntries(participants.map((p, i) => [p.id, left + colW * i + colW / 2]))
  let y = startY, body = ''
  for (const row of rows) {
    if (row.section) {
      const fill = row.gate ? C.gateFill : C.band, ink = row.gate ? C.gateInk : C.ink, stroke = row.gate ? C.gateLine : C.line
      assert(textWidth(row.section, 14, true) + 40 <= width - 2 * left, `faixa larga demais: ${row.section}`)
      body += `<rect x="${left - 16}" y="${y + 4}" width="${width - 2 * left + 32}" height="${sectionH - 8}" rx="6" fill="${fill}" stroke="${stroke}"/>${text(left, y + 23, row.section, { size:14, weight:700, fill:ink })}`
      y += sectionH
      continue
    }
    assert(row.from in x && row.to in x, `participante desconhecido: ${row.from} -> ${row.to}`)
    const lineY = y + 27, size = 13, w = textWidth(row.label, size)
    if (row.from === row.to) {
      const cx = x[row.from], right = cx + 40 + w <= width - 16
      body += `<path d="M${cx} ${lineY - 12}h26v16h-20" fill="none" stroke="${C.accent}" stroke-width="2" marker-end="url(#${id})"/>`
      const tx = right ? cx + 34 : cx - 10
      assert(right || cx - 10 - w >= 16, `rotulo nao cabe: ${row.label}`)
      body += `<rect x="${(right ? tx : tx - w) - 4}" y="${lineY - 24}" width="${w + 8}" height="18" rx="3" fill="${C.ground}" opacity="0.94"/>${text(tx, lineY - 10, row.label, { size, anchor: right ? 'start' : 'end' })}`
    } else {
      const a = x[row.from], b = x[row.to], min = Math.min(a, b)
      body += `<path d="M${a} ${lineY}H${b + (b > a ? -6 : 6)}" stroke="${C.accent}" stroke-width="2"${row.reply ? ' stroke-dasharray="6 4"' : ''} marker-end="url(#${id})"/>`
      let tx = min + 10
      if (tx + w > width - 16) tx = width - 16 - w
      assert(tx >= 16, `rotulo nao cabe: ${row.label}`)
      body += `<rect x="${tx - 4}" y="${lineY - 20}" width="${w + 8}" height="17" rx="3" fill="${C.ground}" opacity="0.94"/>${text(tx, lineY - 7, row.label, { size })}`
    }
    y += rowH
  }
  const height = y + 30
  const heads = participants.map(p => {
    const cx = x[p.id]
    assert(textWidth(p.label, 15, true) <= colW - 24 && textWidth(p.sub ?? '', 12) <= colW - 24, `cabecalho largo demais: ${p.label}`)
    return `<line x1="${cx}" y1="${top + headH}" x2="${cx}" y2="${height - 24}" stroke="${C.line}" stroke-width="1.5" stroke-dasharray="5 5"/><rect x="${cx - colW / 2 + 10}" y="${top}" width="${colW - 20}" height="${headH}" rx="10" fill="${C.white}" stroke="${C.line}"/>${text(cx, top + 25, p.label, { size:15, weight:700, fill:C.ink, anchor:'middle' })}${p.sub ? text(cx, top + 44, p.sub, { size:12, fill:C.muted, anchor:'middle' }) : ''}`
  }).join('')
  return frame(width, height, title, subtitle, heads + body, id)
}

/**
 * Caixas e setas com coordenadas explicitas. zones: [{ x, y, w, h, label }]; boxes: [{ x, y, w, h, title,
 * lines, tone }]; edges: [{ points:[[x,y],...], label, at:[x,y], anchor, dashed }].
 */
export function boxSvg(title, { width, height, zones=[], boxes=[], edges=[] }, { subtitle='Diagrama gerado das fontes deste checkout; nao e captura de tela', id='seta-caixas' }={}) {
  for (const b of boxes) assert(b.x >= 16 && b.y >= 90 && b.x + b.w <= width - 16 && b.y + b.h <= height - 16, `caixa fora da tela: ${b.title}`)
  for (let i = 0; i < boxes.length; i++) for (let j = i + 1; j < boxes.length; j++) {
    const a = boxes[i], b = boxes[j]
    assert(a.x + a.w <= b.x || b.x + b.w <= a.x || a.y + a.h <= b.y || b.y + b.h <= a.y, `caixas sobrepostas: ${a.title} / ${b.title}`)
  }
  // Rotulo de zona nao pode ser cortado por seta nem coberto por rotulo de seta.
  const zoneLabels = zones.map(z => ({ x:z.x + 10, y:z.y + 6, w:textWidth(z.label, 13, true) + 8, h:18, label:z.label }))
  const hits = (r, x1, y1, x2, y2) => Math.max(x1, x2) >= r.x && Math.min(x1, x2) <= r.x + r.w && Math.max(y1, y2) >= r.y && Math.min(y1, y2) <= r.y + r.h
  for (const e of edges) {
    for (let i = 1; i < e.points.length; i++) for (const r of zoneLabels)
      assert(!hits(r, ...e.points[i - 1], ...e.points[i]), `seta corta o rotulo da zona: ${r.label}`)
    if (e.label) {
      const w = textWidth(e.label, 12), anchor = e.anchor ?? 'start', [lx, ly] = e.at
      const rx = anchor === 'end' ? lx - w : anchor === 'middle' ? lx - w / 2 : lx
      for (const r of zoneLabels) assert(!hits(r, rx - 4, ly - 13, rx + w + 4, ly + 4), `rotulo de seta sobre o rotulo da zona: ${r.label}`)
    }
  }
  const zoneSvg = zones.map(z => `<rect x="${z.x}" y="${z.y}" width="${z.w}" height="${z.h}" rx="14" fill="none" stroke="${C.line}" stroke-dasharray="7 6"/>${text(z.x + 14, z.y + 20, z.label, { size:13, weight:700, fill:C.muted })}`).join('')
  const boxSvgs = boxes.map(b => {
    const tone = TONES[b.tone ?? 'default'], lines = b.lines ?? []
    assert(textWidth(b.title, 16, true) <= b.w - 24, `titulo nao cabe na caixa: ${b.title}`)
    for (const l of lines) assert(textWidth(l, 13) <= b.w - 24, `linha nao cabe na caixa ${b.title}: ${l}`)
    assert(30 + lines.length * 18 <= b.h - 6, `linhas demais na caixa: ${b.title}`)
    return `<g><rect x="${b.x}" y="${b.y}" width="${b.w}" height="${b.h}" rx="12" fill="${tone.fill}" stroke="${tone.stroke}" stroke-width="1.5"/><rect x="${b.x}" y="${b.y}" width="6" height="${b.h}" rx="3" fill="${tone.head}"/>${text(b.x + 16, b.y + 25, b.title, { size:16, weight:700, fill:tone.head })}${lines.map((l, i) => text(b.x + 16, b.y + 46 + i * 18, l, { size:13, fill:C.text })).join('')}</g>`
  }).join('')
  const edgeSvg = edges.map(e => {
    const d = e.points.map(([px, py], i) => `${i ? 'L' : 'M'}${px} ${py}`).join('')
    const label = e.label ? (() => {
      const w = textWidth(e.label, 12), anchor = e.anchor ?? 'start', [lx, ly] = e.at
      const rx = anchor === 'end' ? lx - w : anchor === 'middle' ? lx - w / 2 : lx
      assert(rx >= 16 && rx + w <= width - 16, `rotulo de seta fora da tela: ${e.label}`)
      for (const b of boxes) assert(rx + w + 4 <= b.x || b.x + b.w <= rx - 4 || ly + 4 <= b.y || b.y + b.h <= ly - 13, `rotulo de seta sobre a caixa ${b.title}: ${e.label}`)
      return `<rect x="${rx - 4}" y="${ly - 13}" width="${w + 8}" height="17" rx="3" fill="${C.ground}" opacity="0.94"/>${text(lx, ly, e.label, { size:12, fill:C.muted, anchor })}`
    })() : ''
    return `<path d="${d}" fill="none" stroke="${C.accent}" stroke-width="2"${e.dashed ? ' stroke-dasharray="6 4"' : ''}${e.both ? ` marker-start="url(#${id})"` : ''}${e.arrow === false ? '' : ` marker-end="url(#${id})"`}/>${label}`
  }).join('')
  return frame(width, height, title, subtitle, zoneSvg + edgeSvg + boxSvgs, id)
}

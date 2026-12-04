import fs from 'node:fs/promises'
import path from 'node:path'
import crypto from 'node:crypto'
import { createRequire } from 'node:module'
import { modules } from './modules.mjs'
import { copilotHarnessGuide } from './copilot-harness.mjs'
import { implementerDifferences, implementerFlows, implementerFlowsArtifactUrl, implementerSequences } from './implementer-flows.mjs'
import { agentsDiagram, architectureDiagram, deliveryGateFlow, orchestratorHarnessFlow, orchestratorPortalFlow } from './architecture-flows.mjs'
import { boxSvg, laneSvg } from './diagrams.mjs'
import { classNotes, processes, projectNotes } from './technical-content.mjs'

const root = process.cwd()
const docs = path.join(root, 'docs')
const inventory = JSON.parse(await fs.readFile(path.join(root, 'storage/documentation-html/backend-inventory.json'), 'utf8'))
const figures = JSON.parse(await fs.readFile(new URL('./figures.json', import.meta.url), 'utf8'))
const revision = new Intl.DateTimeFormat('pt-BR', { timeZone:'America/Sao_Paulo' }).format(new Date())
const hash = s => crypto.createHash('sha256').update(s).digest('hex').slice(0, 10)
const slug = s => s.normalize('NFD').replace(/\p{M}/gu,'').toLowerCase().replace(/[^a-z0-9]+/g,'-').replace(/^-|-$/g,'')
const escape = value => String(value ?? '').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))
const decode = s => s.replace(/&#(\d+);/g,(_,n)=>String.fromCodePoint(+n)).replace(/&#x([a-f0-9]+);/gi,(_,n)=>String.fromCodePoint(parseInt(n,16))).replace(/&amp;/g,'&').replace(/&quot;/g,'"').replace(/&lt;/g,'<').replace(/&gt;/g,'>')
const cleanXml = xml => decode(String(xml ?? '').replace(/<see\s+cref="([^"]+)"\s*\/>/g,'$1').replace(/<paramref\s+name="([^"]+)"\s*\/>/g,'$1').replace(/<\/?(?:para|summary|remarks|returns)[^>]*>/g,'\n').replace(/<[^>]+>/g,' ').replace(/\/\/\//g,'').replace(/\n\s*\n/g,'\n').trim())
const xmlSummary = xml => cleanXml((String(xml ?? '').match(/<summary>([\s\S]*?)<\/summary>/)||[])[1] ?? '')
const paragraphs = texts => texts.map(t=>`<p>${escape(t)}</p>`).join('')
const list = texts => `<ul>${texts.map(t=>`<li>${escape(t)}</li>`).join('')}</ul>`
const table = (headers, rows) => `<div class="table-wrap"><table><thead><tr>${headers.map(h=>`<th scope="col">${escape(h)}</th>`).join('')}</tr></thead><tbody>${rows.map(r=>`<tr>${r.map(c=>`<td>${c}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`
const code = value => `<code>${escape(value)}</code>`
const types = inventory.Types
const projects = [...new Set(types.map(t=>t.Project))].sort()
const shortProject = p => p.replace('PeopleBudget.Orchestrator.', '')
const projectFile = p => `projeto-${slug(shortProject(p))}.html`
// Pagina da classe = classes/<projeto>/<nome>.html. So quando o mesmo nome aparece mais de uma vez no
// projeto (classe partial em varios arquivos, tipo aninhado homonimo) entra um sufixo legivel: o
// arquivo de origem ou a classe externa; o hash fica apenas como ultimo recurso.
const pageBase = type => `classes/${slug(shortProject(type.Project))}/${slug(type.Name).slice(0,65)}`
const baseCount = new Map()
for (const type of types) baseCount.set(pageBase(type), (baseCount.get(pageBase(type)) ?? 0) + 1)
const usedPages = new Set()
for (const type of types) {
  type.Key = `${type.Project}|${type.Namespace}|${type.Container}|${type.Name}|${type.Source}`
  const base = pageBase(type)
  const qualifier = slug(path.basename(type.Source ?? '', '.cs')) || slug(type.Container ?? '')
  let page = baseCount.get(base) === 1 ? `${base}.html` : `${base}-${qualifier}.html`
  if (usedPages.has(page)) page = `${base}-${slug(type.Container ?? '') || qualifier}-${hash(type.Key)}.html`
  usedPages.add(page)
  type.Page = page
  type.FullName = [type.Namespace,type.Container,type.Name].filter(Boolean).join('.')
}
const names = new Map()
for (const type of types) names.set(type.Name,[...(names.get(type.Name)||[]),type])
const references = new Map()
for (const consumer of types) for (const identifier of new Set(consumer.References)) if(names.has(identifier)) {
  for(const target of names.get(identifier)) if(target.Key !== consumer.Key && target.Source !== consumer.Source)
    references.set(target.Key,[...(references.get(target.Key)||[]),consumer])
}
const stats = { modules: modules.length, types:types.length, classes:types.filter(t=>t.Kind==='ClassDeclaration').length, methods:types.reduce((n,t)=>n+(t.Methods||[]).length,0), properties:types.reduce((n,t)=>n+(t.Properties||[]).length+(t.PrimaryParameters||[]).length,0), projects:projects.length, screenshots:figures.length }
const search = []
const writes = []
function put(relative, content) { writes.push([path.join(docs,relative),content.replace(/[ \t]+(?=\r?$)/gm,'').trimEnd()+'\n']) }
function linkToClass(name, prefix='') {
  const matches = names.get(name)||[]
  if(matches.length===1) return `<a href="${prefix}${matches[0].Page}">${code(name)}</a>`
  if(matches.length>1) return `<a href="${prefix}classes.html?q=${encodeURIComponent(name)}">${code(name)} <small>(${matches.length} declaracoes)</small></a>`
  return code(name)
}
function sourceLink(source,line) {
  return `<code class="source">${escape(source)}:${line}</code>`
}
function shell(kind, filename, title, intro, body, options={}) {
  const process=kind==='tecnica'?processes.find(p=>p.file===filename):undefined
  if(process) {
    const images=figures.filter(f=>f.module===process.module).sort((a,b)=>Number(Boolean(b.step))-Number(Boolean(a.step))).slice(0,2)
    if(images.length)body+=`<section><h2>Imagens reais do processo no Portal</h2><p>As telas abaixo foram capturadas na sessao autenticada. Elas localizam os controles e os cadastros relacionados ao fluxo tecnico descrito acima.</p>${images.map(f=>realScreenshot(f,'../manual/assets/capturas/')).join('')}</section>`
  }
  const headings=[]
  body=body.replace(/<h2>([\s\S]*?)<\/h2>/g,(_,label)=>{const id='secao-'+(headings.length+1);headings.push({id,label});return `<h2 id="${id}">${label}</h2>`})
  const contents=headings.length>2?`<details class="page-toc"${headings.length<15?' open':''}><summary>Nesta pagina · ${headings.length} secoes</summary><nav aria-label="Secoes desta pagina">${headings.map(h=>`<a href="#${h.id}">${h.label.replace(/<[^>]+>/g,'')}</a>`).join('')}</nav></details>`:''
  const depth = filename.split('/').length-1
  const up = '../'.repeat(depth)
  const shared = up+'../assets/'
  const toManual = kind==='manual' ? up : up+'../manual/'
  const toTech = kind==='manual' ? up+'../documentacao-tecnica/' : up
  const navigation = kind==='manual'
    ? modules.map(m=>`<a href="${up}${m.id}.html" ${filename===m.id+'.html'?'aria-current="page"':''}>${escape(m.title)}</a>`).join('')
    : `<h3>Guias</h3><a href="${up}guia-skills-agentes-tools.html" ${filename==='guia-skills-agentes-tools.html'?'aria-current="page"':''}>Skills, agentes e tools</a><h3>Processos</h3>${processes.map(p=>`<a href="${up}${p.file}">${escape(p.title)}</a>`).join('')}<h3>Projetos e classes</h3><a href="${up}classes.html">Indice de todos os tipos</a>${projects.map(p=>`<a href="${up}${projectFile(p)}">${escape(shortProject(p))}</a>`).join('')}<a href="${up}frontend.html">Frontend: componentes e hooks</a><a href="${up}endpoints.html">Endpoints e contratos HTTP</a>`
  const html=`<!doctype html>
<html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>${escape(title)} · Workflow AI</title><meta name="description" content="${escape(intro)}"><link rel="stylesheet" href="${shared}guide.css"><script defer src="${shared}search-index.js"></script><script defer src="${shared}guide.js"></script></head>
<body data-guide="${kind}" data-search-root="${up}../"><a class="skip" href="#conteudo">Ir para o conteudo</a><header class="toolbar"><a class="brand" href="${up}index.html"><span class="brand-icon" aria-hidden="true">W</span><span>Workflow AI<small>${kind==='manual'?'Guia passo a passo':'Documentacao tecnica'}</small></span></a><div class="toolbar-actions"><a href="${toManual}index.html">Guia do usuario</a><a href="${toTech}index.html">Documento tecnico</a><button type="button" data-theme aria-label="Alternar tema">Tema</button><button type="button" data-print>Imprimir</button></div></header>
<div class="layout"><aside class="sidebar"><form role="search" class="search-form"><label for="doc-search">Buscar nos dois guias</label><input id="doc-search" type="search" placeholder="Modulo, classe, metodo..." autocomplete="off"><button type="submit">Buscar</button></form><div id="search-results" aria-live="polite" hidden></div><nav aria-label="Navegacao do guia"><a href="${up}index.html">Inicio deste guia</a>${navigation}</nav></aside>
<main id="conteudo" class="article"><nav class="breadcrumb" aria-label="Trilha"><a href="${up}index.html">${kind==='manual'?'Guia do usuario':'Documento tecnico'}</a><span aria-hidden="true">/</span><span>${escape(title)}</span></nav><p class="eyebrow">Revisao ${revision} · HTML local · fontes do checkout</p><h1>${escape(title)}</h1><p class="lead">${escape(intro)}</p>${contents}${body}<footer><p>Conteudo vinculado ao codigo deste checkout. Instrucoes do projeto, permissoes e estado real da operacao continuam sendo verificados no sistema.</p><p><a href="${toManual}index.html">Guia passo a passo</a> · <a href="${toTech}index.html">Documentacao tecnica</a> · Revisao ${revision}</p></footer></main></div><dialog id="image-dialog"><button type="button" data-close-image aria-label="Fechar imagem">Fechar</button><img alt=""><p></p></dialog></body></html>`
  put(`${kind==='manual'?'manual':'documentacao-tecnica'}/${filename}`,html)
  if(options.index!==false) search.push({title,kind:kind==='manual'?'Modulo':'Tecnica',text:intro+' '+(options.terms||''),url:`${kind==='manual'?'manual':'documentacao-tecnica'}/${filename}`})
}
function flowSvg(title, nodes, subtitle='Diagrama do fluxo atual; nao e captura de tela') {
  const width=1100, height=125+nodes.length*99
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}" role="img"><title>${escape(title)}</title><defs><marker id="arrow" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10Z" fill="#087b96"/></marker></defs><rect width="1100" height="${height}" rx="18" fill="#f1f7fb"/><text x="42" y="47" font-family="Arial,sans-serif" font-size="25" font-weight="700" fill="#09394f">${escape(title)}</text><text x="42" y="76" font-family="Arial,sans-serif" font-size="16" fill="#476476">${escape(subtitle)}</text>${nodes.map((node,i)=>`<g><rect x="45" y="${100+i*99}" width="1010" height="75" rx="12" fill="${i%2?'#e3f5f8':'white'}" stroke="#94bbc9"/><circle cx="82" cy="${137+i*99}" r="22" fill="#087b96"/><text x="82" y="${144+i*99}" text-anchor="middle" font-family="Arial,sans-serif" font-size="20" fill="white">${i+1}</text><text x="120" y="${130+i*99}" font-family="Arial,sans-serif" font-size="19" font-weight="700" fill="#123d53">${escape(node[0])}</text><text x="120" y="${154+i*99}" font-family="Arial,sans-serif" font-size="16" fill="#476476">${escape(node[1].slice(0,107))}</text>${i<nodes.length-1?`<path d="M550 ${175+i*99}V${193+i*99}" stroke="#087b96" stroke-width="2" marker-end="url(#arrow)"/>`:''}</g>`).join('')}</svg>`
}
function figure(src, alt, caption, dimensions) {
  return `<figure><a href="${escape(src)}" data-image><img src="${escape(src)}" alt="${escape(alt)}"${dimensions?` width="${dimensions.width}" height="${dimensions.height}"`:''} loading="lazy" decoding="async"></a><figcaption>${escape(caption)}</figcaption></figure>`
}
function realScreenshot(f,prefix='assets/capturas/') {
  const date=new Intl.DateTimeFormat('pt-BR',{dateStyle:'short',timeStyle:'short',timeZone:'America/Sao_Paulo'}).format(new Date(f.capturedAt))
  return figure(prefix+f.file,f.alt,`${f.caption} Captura real do Portal em ${date} (America/Sao_Paulo). Tela: ${f.route}.`,f).replace('<figure>','<figure class="portal-capture" data-capture="'+escape(f.file)+'">')
}
function moduleArticle(m, technical=false) {
  const techPrefix=technical?'':'../documentacao-tecnica/'
  const diagram = technical?`../manual/assets/fluxos/${m.id}.svg`:`assets/fluxos/${m.id}.svg`
  let html=`<section id="o-que-e"><h2>O que e</h2><p>${escape(m.what)}</p></section><section id="para-que-serve"><h2>Para que serve</h2><p>${escape(m.purpose)}</p></section><section id="quem-utiliza"><h2>Quem utiliza: Portal, chat, CLI e MAF</h2><p>${escape(m.audience)}</p>${list(m.channels)}</section><section id="preparacao"><h2>Antes de comecar</h2><p><strong>Entrada:</strong> ${code(m.route)}.</p>${list(m.prerequisites)}</section><section id="funcionalidade"><h2>Funcionalidade detalhada</h2>${paragraphs(m.details)}${figure(diagram,'Fluxo de '+m.title,'Sequencia de uso e verificacao do modulo, derivada do fluxo descrito abaixo.')}${table(['Informacao ou controle','Significado e uso'],m.fields.map(r=>r.map(escape)))}</section><section id="passo-a-passo"><h2>Passo a passo</h2><ol class="steps">${m.steps.map(([title,text],i)=>`<li id="passo-${i+1}"><h3>${escape(title)}</h3><p>${escape(text)}</p><p class="checkpoint"><strong>Verificacao:</strong> ${escape(checkpoint(m,i))}</p></li>`).join('')}</ol></section>`
  const images=figures.filter(f=>f.module===m.id)
  if(images.length && !technical) {
    for(const f of images.filter(f=>f.step)) {
      const step=Math.min(f.step,m.steps.length)
      const pattern=new RegExp(`(<li id="passo-${step}">[\\s\\S]*?)(</li>)`)
      html=html.replace(pattern,(_,content,end)=>content+realScreenshot(f)+end)
    }
    const extra=images.filter(f=>!f.step)
    if(extra.length)html+=`<section id="imagens"><h2>Configuracao real no Portal</h2><p>Cadastros consultados na sessao autenticada para localizar as configuracoes relacionadas ao processo.</p>${extra.map(f=>realScreenshot(f)).join('')}</section>`
  }
  html+=`<section id="resultado-esperado"><h2>Resultado esperado e como conferir</h2><p>${escape(resultFor(m))}</p><p>Se um dado, estado ou evidencia nao estiver disponivel, registre essa ausencia. Nao conclua o procedimento somente porque o comando foi aceito, a tela abriu ou o processo permanece em execucao.</p></section><section id="erros"><h2>Erros comuns e diagnostico</h2>${table(['Sintoma','Verificacao e encaminhamento'],m.errors.map(r=>r.map(escape)))}</section><section id="implementacao"><h2>Onde esta implementado</h2><p>Componente de entrada: ${code('src/frontend/src/pages/'+m.source)}. O detalhamento por classe mostra contratos, metodos, dependencias e linhas de origem.</p><div class="class-links">${m.classes.map(c=>linkToClass(c,techPrefix)).join(' ')}</div><p><a href="${techPrefix}frontend.html">Consultar componentes, hooks e rotas do Frontend</a> · <a href="${techPrefix}endpoints.html">Consultar contratos HTTP</a></p></section>`
  if (m.id === '15-mcp' && !technical) html += copilotHarnessGuide
  if (m.id === '11-agentes' && !technical) html += architectureGuide() + implementerFlowsGuide()
  return html
}
function implementerFlowsGuide() {
  const flows=implementerFlows.map(f=>{
    const sequence=implementerSequences.find(s=>s.id===f.id)
    return `<h3>${escape(f.title)}</h3>${figure(`assets/fluxos/11-agentes-${f.id}-sequencia.svg`,sequence.title,'Sequencia entre o agente, o Jira, os subagentes, o CodeReviewer e o Portal. A faixa amarela e o gate de entrega.')}${figure(`assets/fluxos/11-agentes-${f.id}.svg`,f.title,'Passos que o agente segue na ordem das instrucoes gravadas no agente e do gate de entrega.')}${table(['#','Passo','O que faz','Origem na instrucao'],f.steps.map(([t,d,s],i)=>[String(i+1),escape(t),escape(d),escape(s)]))}`
  }).join('')
  return `<section id="execucao-issue"><h2>Execucao de uma ISSUE: Backend e Frontend</h2><p>Simulacao dos passos do ExpertDeveloper e do FrontendSpecialist ao executar uma ISSUE. Os dois leem e entendem a ISSUE, comentam o plano no Jira e pedem a branch ao subagente DevopsEngineer, que parte de master/main para hotfix e de develop/dev para atividade normal. So o Backend passa pelo MongoDbSpecialist: linha de base antes de alterar consulta, explain antes e depois e parecer antes do commit.</p><p>Depois da implementacao vem o gate de entrega: parecer do CodeReviewer, commit, push e PR pelo Devops para a mesma base de origem, comentario na ISSUE com o resumo e o link de cada PR, horas lancadas e atividade concluida. No harness, quem confere e o ma-hooks (delivery_coverage_gate e end-activity); no Portal, o MAF conclui o workflow e publica o comentario de entrega quando o agente nao comentou. Os tokens de cada passo ficam gravados na execucao.</p><p>Visao geral do encadeamento dos agentes e do orquestrador: <a href="#arquitetura">Arquitetura, orquestrador e fluxo dos agentes</a>. Regras do gate: <a href="../documentacao-tecnica/processo-execucao-de-atividade.html">processo tecnico da execucao da atividade</a>. Versao interativa (sequencia e gate): <a href="${escape(implementerFlowsArtifactUrl)}" target="_blank" rel="noopener">Agentes Backend e Frontend</a>.</p>${flows}<h3>Diferencas entre Backend e Frontend</h3>${table(['Item','Backend','Frontend'],implementerDifferences.map(r=>r.map(escape)))}</section>`
}
function architectureGuide() {
  return `<section id="arquitetura"><h2>Arquitetura do projeto</h2><p>O Portal React (Vite) e as CLIs dos desenvolvedores falam com uma unica API .NET. A API guarda cadastros e execucoes no MongoDB do orquestrador, publica o andamento por SignalR e expoe o gateway MCP /mcp. As CLIs chegam ao gateway pela ponte ma-hooks mcp-proxy. O Worker roda em processo separado: varre a fila, executa o workflow no MAF e chama as CLIs claude, gemini, codex e copilot. O RAG.Api atende busca e indexacao; as Migrations versionam banco e catalogo.</p><p>Integracoes (Jira, Azure DevOps, Datadog, Figma, Playwright, Microsoft Learn, markitdown e drawio), bases do produto DEV/PROD e banco de controle peoplebudget sao alcancados pelo gateway, sempre com a credencial cadastrada no banco.</p>${figure('assets/diagramas/arquitetura.svg','Arquitetura do Workflow AI','Componentes e ligacoes principais. Detalhes por projeto na documentacao tecnica.')}<p><a href="../documentacao-tecnica/arquitetura-geral.html">Arquitetura geral na documentacao tecnica</a> · <a href="../documentacao-tecnica/processo-gateway-mcp.html">Gateway MCP</a></p></section><section id="orquestrador"><h2>Fluxo do orquestrador</h2><p>Ha dois caminhos para a mesma atividade. Pelo Portal, o workflow roda no servidor: a execucao entra na fila, o Worker a reivindica e o MAF conduz os passos, parando em cada gate de aprovacao. Pela sessao com harness, a propria CLI conduz a ISSUE no workflow Harness, e o ma-hooks registra a atividade, aplica as guardas, envia os tokens e confere a entrega.</p><h3>Pelo Portal (MAF)</h3>${figure('assets/diagramas/orquestrador-portal.svg','Fluxo do orquestrador pelo Portal','Da criacao da atividade a conclusao com tokens e comentario de entrega no tracker.')}<h3>Pela sessao com harness</h3>${figure('assets/diagramas/orquestrador-harness.svg','Fluxo do orquestrador pelo harness','Hooks do ma-hooks por evento, do inicio da sessao ao end-activity.')}<h3>Gate de entrega do harness</h3><p>O mesmo servico decide o fim de turno (Stop no Claude Code e no Codex, agentStop no Copilot, AfterAgent no Gemini) e o end-activity. As etapas sao avaliadas em ordem; a primeira pendencia volta ao agente como instrucao. Depois de tres bloqueios para as mesmas pendencias o fim de turno so avisa, mas o end-activity continua recusando. O override e explicito: end-activity --force-close --reason, com o motivo registrado na execucao.</p>${figure('assets/diagramas/gate-entrega.svg','Gate de entrega do harness','Etapas avaliadas pelo delivery_coverage_gate e pelo end-activity.')}<p><a href="../documentacao-tecnica/processo-execucao-de-atividade.html">Execucao da atividade: gate de entrega e tokens</a> · <a href="../documentacao-tecnica/processo-mongo-review.html">Gate MongoDB</a></p></section><section id="fluxo-agentes"><h2>Fluxo dos agentes</h2><p>O SDD - Fullstack comeca pelo refinamento (ProductOwner, mesa redonda, RequirementsAnalyst e SystemsArchitect) e entrega o tecnico.md aos implementadores. Os workflows Basico Backend e Basico Frontend comecam direto na implementacao. Backend e Frontend delegam a um nivel so: DevopsEngineer para branch e PR, MongoDbSpecialist so no Backend e CodeReviewer para o parecer do diff. O ProductOwnerFinal e a ultima fase dos workflows do catalogo; no harness, o gate de entrega cobra o comentario com os PRs e o fechamento.</p>${figure('assets/diagramas/agentes-encadeamento.svg','Encadeamento dos agentes','Agentes ativos do catalogo (Seed/agents.json e migrations). WorkflowOrchestrator e DeliveryEngineer estao inativos e ficam fora.')}<p>Detalhe do Backend e do Frontend, com diagramas de sequencia: <a href="#execucao-issue">execucao de uma ISSUE</a>. Como chamar cada agente: <a href="../documentacao-tecnica/guia-skills-agentes-tools.html">guia de skills, agentes e tools</a>.</p></section>`
}
function checkpoint(m,i) {
  if(i===m.steps.length-1) return resultFor(m)
  const next=m.steps[i+1][0]
  return `Confira o resultado desta etapa antes de avancar para "${next}". Se houver falha ou ausencia de informacao, use o diagnostico deste modulo.`
}
function resultFor(m) {
  if(m.id==='29-code-review') return 'Relatorio code-review.md salvo, cada aceite com evidencia do diff e checked somente nos itens validados; pendencias visiveis para a decisao do gate.'
  if(m.id==='30-mongodb-eficiencia') return 'Parecer associado a revisao Git atual, chamada do especialista confirmada e capturas comparaveis quando houver percentual. O check anterior ao commit deve aceitar a mesma revisao entregue.'
  if(m.id==='22-saude-rag') return 'Fontes do projeto atualizadas sem falha parcial e uma consulta de prova que recupere o documento esperado, com o caminho real de busca identificado.'
  if(m.id==='06-sincronizacao') return 'Grupos executados com estado final e arquivos materializados a partir da fonte correta, sem tratar uma simulacao como aplicacao.'
  if(m.id==='05-executar-atividade'||m.id==='09-execucao-ao-vivo') return 'Estado final, decisoes e artefatos coerentes com a ISSUE e com o fluxo realmente executado; uma atividade pendente de gate continua pendente.'
  if(m.id==='24-pastas-rag') return 'Origem, extensoes, padroes e cobertura compreendidos no projeto correto; a correcao do cadastro precisa ser seguida por indexacao e prova de recuperacao.'
  return `O objetivo do modulo foi atendido no projeto correto: ${m.purpose} Confira o registro, a evidencia ou o estado exibido antes de encerrar a operacao.`
}

for(const m of modules) {
  put(`manual/assets/fluxos/${m.id}.svg`,flowSvg(m.title,m.steps))
  if(m.id==='11-agentes') for(const f of implementerFlows) put(`manual/assets/fluxos/11-agentes-${f.id}.svg`,flowSvg(f.title,f.steps,'Execucao simulada de uma ISSUE pelas instrucoes do agente'))
  if(m.id==='11-agentes') for(const s of implementerSequences) put(`manual/assets/fluxos/11-agentes-${s.id}-sequencia.svg`,laneSvg(s.title,s.participants,s.rows,{id:`seta-${s.id}`}))
  shell('manual',m.id+'.html',m.title,m.purpose,moduleArticle(m),{terms:m.route+' '+m.classes.join(' ')})
}
const architectureSvg=boxSvg('Arquitetura do Workflow AI',architectureDiagram,{id:'seta-arquitetura'})
put('manual/assets/diagramas/arquitetura.svg',architectureSvg)
put('manual/assets/diagramas/agentes-encadeamento.svg',boxSvg('Encadeamento dos agentes do catalogo',agentsDiagram,{id:'seta-agentes'}))
put('manual/assets/diagramas/orquestrador-portal.svg',flowSvg('Orquestrador pelo Portal (MAF)',orchestratorPortalFlow))
put('manual/assets/diagramas/orquestrador-harness.svg',flowSvg('Orquestrador pela sessao com harness',orchestratorHarnessFlow))
put('manual/assets/diagramas/gate-entrega.svg',flowSvg('Gate de entrega do harness',deliveryGateFlow,'Etapas em ordem; a primeira pendencia volta ao agente como instrucao'))
shell('manual','index.html','Guia passo a passo do Workflow AI','Como preparar o ambiente, usar cada modulo e verificar o resultado de uma atividade.',`<section><h2>Como usar este guia</h2><p>Comece pelo acesso e pela Configuracao pessoal. Cada modulo apresenta o que e, para que serve, quem utiliza, precondicoes, funcionalidade detalhada, passos, resultado esperado, diagnostico e implementacao correspondente.</p><div class="stats"><div><strong>${stats.modules}</strong><span>modulos e jornadas</span></div><div><strong>${stats.screenshots}</strong><span>capturas reais do Portal</span></div><div><strong>${stats.projects}</strong><span>projetos do backend detalhados</span></div></div><p>Chat e uma interface de conversa; CLI e o processo local do modelo; MAF e o Microsoft Agent Framework que conduz o workflow no servidor. O mesmo catalogo pode apoiar esses caminhos, com controles e rastreabilidade diferentes.</p></section><section><h2>Roteiros de inicio</h2><div class="cards">${modules.map(m=>`<a class="card" href="${m.id}.html"><span>${m.id.slice(0,2)}</span><h3>${escape(m.title)}</h3><p>${escape(m.what)}</p></a>`).join('')}</div></section><section><h2>O que uma imagem comprova</h2><p>As imagens foram capturadas no Portal real com a conta autorizada. Cada legenda informa data e tela de origem. Os diagramas complementam as capturas para explicar os fluxos tecnicos. O estado real de uma operacao deve ser conferido na execucao, no cadastro e no artefato correspondente.</p></section>`)

function channelDescription(t) {
  const p=shortProject(t.Project)
  if(p==='Hooks') return ['Chat no editor/CLI: integra eventos e ferramentas da sessao quando o harness esta ligado.','MAF: este tipo nao substitui o motor de passos do servidor.','Portal: fornece contexto e configuracao consumidos pela integracao.']
  if(p==='AgentFramework'||p==='Worker') return ['MAF: participa do motor, composicao ou execucao no servidor conforme os consumidores abaixo.','Chat/CLI: pode ser o transporte de geracao invocado pela infraestrutura; nao significa que esta classe seja uma skill.','Portal: inicia e acompanha o trabalho que chega a este componente.']
  if(p==='API'||p==='RAG.Api'||p==='Web') return ['Portal/chat: chega aos casos de uso por contratos HTTP e middleware.','CLI: pode consumir contratos por integracoes autorizadas; nao executa o controller como skill.','MAF: compartilha casos de uso/infraestrutura quando o grafo de servicos o registra.']
  if(p==='Migrations') return ['Manutencao: aplicado pelo executavel de migrations no banco configurado.','Chat/CLI: operador pode conduzir a manutencao autorizada; nao e um passo automatico de conversa.','MAF: consome o estado resultante do cadastro; nao executa a migration por ela existir.']
  return ['Portal/chat: consumo indireto pelos hosts e casos de uso que referenciam o tipo.','CLI: consumo pela integracao da sessao ou pelo transporte configurado, conforme os consumidores reais.','MAF: consumo pelo grafo registrado e pelo fluxo que solicita esta responsabilidade.']
}
function purposeOf(t) {
  if(classNotes[t.Name]) return classNotes[t.Name].what
  const summary=xmlSummary(t.Documentation)
  if(summary) return summary
  if(t.Kind==='EnumDeclaration') return `Enumeracao ${t.Name}, com os discriminadores declarados nesta fonte. Os valores explicitos e implicitos estao listados abaixo; o tipo por si so nao define a representacao no banco.`
  if(t.Kind.includes('Interface')) return `Contrato ${t.Name} declarado no namespace ${t.Namespace}. Define a superficie que os consumidores podem solicitar, com as assinaturas detalhadas nesta pagina.`
  const handler=t.Bases.find(b=>b.startsWith('IRequestHandler<'))
  if(handler) return `Implementa ${handler}: recebe o pedido tipado pelo MediatR e executa o metodo Handle. As chamadas, condicoes e excecoes encontradas na implementacao estao discriminadas abaixo.`
  if(t.Kind.includes('Record')||t.Name.endsWith('Dto')||t.Name.endsWith('Request')||t.Name.endsWith('Response')) return `Estrutura tipada ${t.Name}, utilizada para transportar os campos declarados entre os consumidores desta fonte. Propriedades e parametros posicionais compoem seu contrato; nao e um processo executado isoladamente.`
  return `Tipo ${t.Name} do projeto ${shortProject(t.Project)}, declarado em ${t.Source}. Seu contrato, dependencias, membros e operacoes implementadas estao detalhados abaixo com a referencia de origem.`
}
function classArticle(t) {
  const prefix='../../'
  const depth=5
  const note=classNotes[t.Name]
  const callers=[...new Map((references.get(t.Key)||[]).map(c=>[c.Source,c])).values()]
  const registrations=inventory.Registrations.filter(r=>r.Types.some(n=>n.split('<')[0].split('.').at(-1)===t.Name))
  let html=`<section><h2>O que e</h2><p>${escape(purposeOf(t))}</p>${table(['Atributo','Valor'],[['Nome completo',code(t.FullName)],['Projeto',`<a href="${prefix}${projectFile(t.Project)}">${escape(t.Project)}</a>`],['Declaracao',escape(t.Kind+' · '+t.Modifiers)],['Fonte',sourceLink(t.Source,t.Line,depth)],['Extensao no arquivo',`${t.Line} a ${t.EndLine}`],['Heranca e contratos',t.Bases.length?t.Bases.map(b=>code(b)).join('<br>'):'Sem base explicita nesta declaracao.'],['Atributos C#',code(t.Attributes||'Nenhum atributo na declaracao.')]])}</section><section><h2>Para que serve</h2>${paragraphs(note?.purpose||[purposeOf(t)])}</section><section><h2>Quem utiliza: chat, CLI e MAF</h2>${list(note?.channels||channelDescription(t))}</section>`
  if(note?.flow?.length) html+=`<section><h2>Funcionamento detalhado no fluxo</h2><ol class="steps">${note.flow.map(([h,p])=>`<li><h3>${escape(h)}</h3><p>${escape(p)}</p></li>`).join('')}</ol></section>`
  const primary=t.PrimaryParameters||[]
  const constructors=t.Constructors||[]
  html+=`<section><h2>Construcao e dependencias</h2>${primary.length?table(['Parametro primario','Tipo','Modificador'],primary.map(p=>[code(p.Name),code(p.Type),escape(p.Modifiers)])):'<p>Sem parametros de construtor primario nesta declaracao.</p>'}${constructors.map(c=>`<h3>${code(c.Signature)}</h3><p>${escape(xmlSummary(c.Documentation))}</p>${table(['Parametro','Tipo'],c.Parameters.map(p=>[code(p.Name),code(p.Type)]))}`).join('')}${registrations.length?table(['Registro DI','Tipos','Fonte'],registrations.map(r=>[escape(r.Lifetime),r.Types.map(code).join('<br>'),sourceLink(r.Source,r.Line,depth)])):'<p>Nenhum registro generico direto AddScoped/AddSingleton/AddTransient deste nome foi localizado. Factories, registros por interface, scanning ou construcao manual devem ser conferidos nos consumidores; essa ausencia nao comprova que o tipo seja inutilizado.</p>'}</section>`
  html+=`<section><h2>Contrato de dados e propriedades</h2>${(t.Properties||[]).length?table(['Propriedade','Tipo e acesso','Documentacao / mapeamento','Fonte'],t.Properties.map(p=>[code(p.Name),code(p.Type)+'<br>'+escape(p.Modifiers)+'<br>'+code(p.Accessors),escape(xmlSummary(p.Documentation))+'<br>'+code(p.Attributes),sourceLink(t.Source,p.Line,depth)])):'<p>Nenhuma propriedade explicita nesta declaracao. Campos de records posicionais aparecem no construtor primario; membros herdados permanecem nos contratos base.</p>'}</section>`
  if(t.EnumValues) html+=`<section><h2>Valores da enumeracao</h2>${table(['Nome','Valor declarado','Descricao XML'],t.EnumValues.map(v=>[code(v.Name),code(v.Value??'Implicito na sequencia C#'),escape(xmlSummary(v.Documentation))]))}</section>`
  html+=`<section><h2>Metodos: entrada, retorno e funcionamento</h2><p>As assinaturas e operacoes abaixo foram extraidas da declaracao atual. Chamadas e condicoes descrevem a estrutura implementada; nao sao uma prova de execucao de todos os ramos.</p>${(t.Methods||[]).length?t.Methods.map((m,i)=>`<details class="method" id="metodo-${i}"${(t.Methods.length<7||note)?' open':''}><summary>${escape(m.Name)} <span>${escape(m.ReturnType)} · linha ${m.Line}</span></summary><pre><code>${escape(m.Signature)}</code></pre>${xmlSummary(m.Documentation)?`<p>${escape(xmlSummary(m.Documentation))}</p>`:''}${m.Parameters.length?table(['Entrada','Tipo','Modificador/padrao'],m.Parameters.map(p=>[code(p.Name),code(p.Type),escape([p.Modifiers,p.Default].filter(Boolean).join(' · '))])):'<p>Sem parametros explicitos.</p>'}<p><strong>Retorno declarado:</strong> ${code(m.ReturnType)}.</p>${m.Calls.length?`<h4>Operacoes chamadas na implementacao</h4><div class="tokens">${m.Calls.map(code).join(' ')}</div>`:'<p>Sem chamadas explicitas no corpo deste metodo ou contrato sem corpo.</p>'}${m.Conditions.length?`<h4>Condicoes de ramificacao</h4><ul>${m.Conditions.map(c=>`<li>${code(c)}</li>`).join('')}</ul>`:''}${m.Throws.length?`<h4>Excecoes explicitas</h4><ul>${m.Throws.map(c=>`<li>${code(c)}</li>`).join('')}</ul>`:''}<p>${sourceLink(t.Source,m.Line,depth)} · termina na linha ${m.EndLine}.</p></details>`).join(''):'<p>Nenhum metodo explicito nesta declaracao. Esse caso e comum em DTOs, records, enums e estruturas cujas operacoes sao herdadas.</p>'}</section>`
  html+=`<section><h2>Persistencia e efeitos observaveis</h2>${t.Collections.length?`<p>Colecoes obtidas diretamente nesta declaracao:</p>${list(t.Collections)}`:'<p>Nao ha nome literal de GetCollection encontrado diretamente nesta declaracao. Persistencia pode ocorrer em uma dependencia; consulte os repositorios e stores usados pelos metodos.</p>'}${paragraphs(note?.effects||[])}</section><section><h2>Consumidores e pontos de integracao</h2><p>Os itens abaixo sao arquivos que mencionam sintaticamente o identificador ${code(t.Name)}. Eles ajudam a localizar consumidores, mas nomes homonimos e referencias a contratos precisam ser resolvidos na fonte; esta lista nao e um grafo de chamadas de runtime.</p>${callers.length?table(['Tipo no arquivo','Projeto','Referencia'],callers.map(c=>[`<a href="${prefix}${c.Page}">${code(c.Name)}</a>`,escape(shortProject(c.Project)),sourceLink(c.Source,c.Line,depth)])):'<p>Nenhuma mencao nominal em outro arquivo foi localizada no inventario. Registros por convencao, factories e nomes em configuracao podem nao produzir uma referencia nominal.</p>'}</section><section><h2>Como validar esta responsabilidade</h2>${list(note?.checks||['Conferir o contrato de entrada e os consumidores relacionados antes de alterar a classe.','Exercitar as condicoes e falhas relevantes dos metodos no caso de uso real; compilacao nao prova o comportamento de todos os ramos.','Verificar efeitos nas dependencias e na saida esperada pelo chamador, incluindo cancelamento e autorizacao quando presentes.'])}<p>${sourceLink(t.Source,t.Line,depth)}</p></section>`
  return html
}

for(const t of types) shell('tecnica',t.Page,t.FullName,purposeOf(t),classArticle(t),{terms:(t.Methods||[]).map(m=>m.Name).join(' ')+' '+t.Source})
for(const project of projects) {
  const scoped=types.filter(t=>t.Project===project)
  const notes=projectNotes[shortProject(project)]||{}
  const csproj=await fs.readFile(path.join(root,'src/backend',project,project+'.csproj'),'utf8')
  const refs=[...csproj.matchAll(/ProjectReference Include="([^"]+)"/g)].map(m=>path.win32.basename(m[1]).replace('.csproj',''))
  const groups=[...new Set(scoped.map(t=>t.Namespace))].sort()
  const rows=scoped.map(t=>[`<a href="${t.Page}">${code(t.Name)}</a>`,escape(t.Kind),escape(t.Namespace),escape(purposeOf(t)),sourceLink(t.Source,t.Line,3)])
  shell('tecnica',projectFile(project),project,notes.what||`Projeto ${shortProject(project)} e suas declaracoes atuais.`,`<section><h2>O que e e para que serve</h2>${paragraphs(notes.purpose||[])}<div class="stats"><div><strong>${scoped.length}</strong><span>tipos declarados</span></div><div><strong>${scoped.reduce((n,t)=>n+(t.Methods||[]).length,0)}</strong><span>metodos explicitos</span></div><div><strong>${new Set(scoped.map(t=>t.Source)).size}</strong><span>arquivos fonte</span></div></div></section><section><h2>Quem utiliza</h2>${list(notes.channels||channelDescription(scoped[0]))}</section><section><h2>Dependencias de projeto</h2>${refs.length?list(refs):'<p>Sem ProjectReference explicito.</p>'}</section><section><h2>Namespaces e responsabilidades</h2>${list(groups)}</section><section><h2>Classe a classe, contrato a contrato</h2><p>Cada nome abre uma pagina propria com propriedades, construcao, metodos, condicoes, operacoes chamadas e referencias de origem. Classes parciais e tipos homonimos mantem a identificacao de fonte.</p>${table(['Tipo','Declaracao','Namespace','Responsabilidade','Fonte'],rows)}</section>`)
}
shell('tecnica','classes.html','Indice de classes, interfaces, records e enumeracoes','Catalogo navegavel de todos os tipos declarados no backend do checkout atual.',`<section><h2>Cobertura verificavel</h2><p>${types.length} declaracoes em ${projects.length} projetos. O inventario inclui tipos internos e aninhados, records posicionais, interfaces e enumeracoes. Arquivos gerados em bin/obj e dependencias nao entram na contagem. Pontos de entrada com top-level statements sao descritos nas paginas dos hosts.</p><p>A busca do menu pesquisa nome, caminho e metodos. Use o nome completo quando houver tipos homonimos.</p></section>${projects.map(p=>`<section><h2>${escape(shortProject(p))}</h2><p><a href="${projectFile(p)}">Abrir a responsabilidade e as dependencias do projeto</a></p>${table(['Tipo','Namespace','Fonte'],types.filter(t=>t.Project===p).map(t=>[`<a href="${t.Page}">${code(t.Name)}</a>`,escape(t.Namespace),escape(t.Source)+':'+t.Line]))}</section>`).join('')}`)

for(const process of processes) {
  const module=modules.find(m=>m.id===process.module)
  put(`documentacao-tecnica/diagramas/${process.id}-atual.svg`,flowSvg(process.title,process.flow))
  shell('tecnica',process.file,process.title,process.what,`<section><h2>O que e</h2><p>${escape(process.what)}</p><h2>Para que serve</h2>${paragraphs(process.purpose)}<h2>Quem utiliza</h2>${list(process.channels)}</section><section><h2>Fluxo detalhado e pontos de decisao</h2>${figure(`diagramas/${process.id}-atual.svg`,process.title,'Diagrama gerado a partir das responsabilidades e transicoes descritas nesta pagina.')}<ol class="steps">${process.flow.map(([h,p])=>`<li><h3>${escape(h)}</h3><p>${escape(p)}</p></li>`).join('')}</ol></section><section><h2>Contratos e persistencia</h2>${paragraphs(process.contracts)}</section><section><h2>Classes envolvidas</h2><div class="class-links">${process.classes.map(c=>linkToClass(c)).join(' ')}</div></section><section><h2>Falhas, consistencia e observabilidade</h2>${list(process.failures)}</section>${module?`<section><h2>Passo a passo do operador</h2><p><a href="../manual/${module.id}.html">Abrir ${escape(module.title)}</a></p></section>`:''}`)
}

put('documentacao-tecnica/diagramas/arquitetura-componentes.svg',architectureSvg)
put('documentacao-tecnica/diagramas/topologia-atual.svg',flowSvg('Topologia e canais do Workflow AI',[
  ['Portal, chat e sessao CLI','Interfaces distintas; identidade e projeto definem o escopo de cada operacao.'],
  ['API e gateway MCP','Contratos HTTP, autenticacao, autorizacao, auditoria e integracoes autorizadas.'],
  ['Application e Domain','Pedidos tipados, regras, agregados e contratos de persistencia.'],
  ['AgentFramework e Worker','Composicao de agentes, transporte de geracao, passos, retornos e gates.'],
  ['RAG e Infrastructure','Fontes, embeddings, BM25, fusao de rankings, repositorios e adaptadores.'],
  ['MongoDB e artefatos','Cadastros, execucoes, metricas, conhecimento e saidas verificaveis da atividade.']]))
shell('tecnica','arquitetura-geral.html','Arquitetura geral e canais de execucao','Responsabilidades, dependencias e fronteiras dos hosts e bibliotecas do sistema.',`<section><h2>O que e</h2><p>O sistema organiza atividades de engenharia por projeto e conecta Portal, sessoes de desenvolvimento e execucao no servidor a um catalogo central de agentes, habilidades, templates e tools.</p><h2>Para que serve</h2><p>Preservar escopo, evidencias e decisoes enquanto diferentes transportes de IA realizam trabalho sobre repositorios reais.</p><h2>Quem utiliza</h2>${list(['Portal/chat: pergunta, configura, inicia e acompanha o trabalho.','CLI com harness: conduz a sessao com contexto, ferramentas e protecoes aplicaveis.','MAF: executa o grafo de workflow no servidor e respeita gates.'])}${figure('diagramas/topologia-atual.svg','Topologia e canais','Responsabilidades logicas; a imagem nao afirma uma implantacao cloud especifica.')}</section><section><h2>Componentes e ligacoes</h2><p>Portal React (Vite) e CLIs dos desenvolvedores chegam a uma API .NET que concentra REST, SignalR e o gateway MCP /mcp. O Worker roda em processo separado, reivindica as execucoes da fila no MongoDB e executa o workflow no MAF com as CLIs claude, gemini, codex e copilot. Integracoes, bases do produto DEV/PROD e banco de controle peoplebudget sao alcancados pelo gateway com a credencial do banco.</p>${figure('diagramas/arquitetura-componentes.svg','Arquitetura do Workflow AI','Componentes, bancos e integracoes do checkout atual.')}<p><a href="../manual/11-agentes.html#arquitetura">Arquitetura, orquestrador e fluxo dos agentes no guia</a> · <a href="processo-execucao-de-atividade.html">Execucao da atividade: gate de entrega e tokens</a> · <a href="processo-gateway-mcp.html">Gateway MCP</a></p></section><section><h2>Camadas e fronteiras</h2>${table(['Projeto','Responsabilidade'],projects.map(p=>[`<a href="${projectFile(p)}">${escape(shortProject(p))}</a>`,escape(projectNotes[shortProject(p)]?.what||'Consultar o inventario do projeto.')]))}</section><section><h2>Entradas dos processos</h2>${table(['Host','Arquivo','Tamanho da fonte'],inventory.Hosts.map(h=>[escape(h.Project),sourceLink(h.Source,1,3),String(h.Lines)+' linhas']))}</section><section><h2>Decisoes que afetam a operacao</h2>${list(['Cadastros vivem no banco; projecoes .ai sao materializadas explicitamente pela sincronizacao.','O harness pode estar desligado. Esse modo nao autoriza chamadas ao gateway ou registros de atividade.','Geracao por CLI e embeddings por API sao capacidades separadas.','Escopo de conhecimento exige projeto conhecido ou compartilhamento explicito.','Uma pagina de documentacao nao substitui o estado real da execucao nem a evidencia do gate.'])}</section>`)
shell('tecnica','catalogo-orquestracao.html','Catalogo de orquestracao e composicao','Como agentes, workflows, habilidades, tools e templates se relacionam sem duplicar responsabilidades.',`<section><h2>O que e e para que serve</h2><p>O catalogo central descreve papeis, capacidades e contratos usados pelo sistema. O workflow define o encadeamento; o agente define a responsabilidade; a habilidade fornece o procedimento; a tool executa uma operacao; o template organiza o texto recebido ou produzido.</p><h2>Quem utiliza</h2>${list(['Portal: mantem os cadastros autorizados.','Chat/CLI: consome o contexto sincronizado e tools disponibilizadas no harness.','MAF: monta o agente a cada passo a partir dos cadastros e do contexto da atividade.'])}</section>${table(['Elemento','Responsabilidade','Guia operacional'],[['Workflow','Grafo, transicoes, gates e limites.','12-workflows'],['Agente','Papel, instrucoes e guardrails.','11-agentes'],['Skill','Procedimento reutilizavel e requisitos.','13-habilidades'],['Tool','Operacao concreta e schema.','14-tools'],['MCP','Disponibilizacao e autenticacao das tools.','15-mcp'],['Template','Contrato de apresentacao carregado do banco.','17-modelos-prompt']].map(([n,r,g])=>[escape(n),escape(r),`<a href="../manual/${g}.html">Abrir guia</a>`]))}<section><h2>Classes de composicao</h2><div class="class-links">${['MafAgentComposer','PromptSections','Workflow','Agent','Skill','PromptTemplate'].map(c=>linkToClass(c)).join(' ')}</div></section><section><h2>Exemplo concreto: entrega Backend</h2><ol class="steps"><li><h3>Contexto e refinamento</h3><p>A atividade define ISSUE e projeto; a preparacao recupera conhecimento e o documento tecnico limita o escopo.</p></li><li><h3>Implementacao e MongoDB</h3><p>Backend utiliza a stack existente e chama MongoDbSpecialist antes do commit. Tools coletam evidencia e o servico persiste o parecer.</p></li><li><h3>Revisao e publicacao</h3><p>CodeReviewer analisa o diff e grava code-review.md. Devops faz commit, push e PR para a mesma base de onde a branch saiu e devolve o bloco PRS.</p></li><li><h3>Entrega e decisao</h3><p>O implementador comenta na ISSUE com o resumo e o link de cada PR, lanca as horas e conclui a atividade. No harness o gate de entrega confere cada etapa; no Portal o MAF publica o comentario de entrega ao concluir. O operador decide os gates pelo fluxo configurado.</p></li></ol></section>`)

const require = createRequire(import.meta.url)
const ts = require(path.join(root,'src/frontend/node_modules/typescript'))
async function sourceFiles(dir) { const out=[]; for(const entry of await fs.readdir(dir,{withFileTypes:true})) { if(entry.isDirectory()) out.push(...await sourceFiles(path.join(dir,entry.name))); else if(/\.(ts|tsx)$/.test(entry.name)&&!/[.](?:test|spec)[.]/.test(entry.name)) out.push(path.join(dir,entry.name)); } return out }
const frontend=[]
for(const file of await sourceFiles(path.join(root,'src/frontend/src'))) {
  const text=await fs.readFile(file,'utf8'), syntax=ts.createSourceFile(file,text,ts.ScriptTarget.Latest,true,file.endsWith('x')?ts.ScriptKind.TSX:ts.ScriptKind.TS)
  const declarations=[]; const calls=new Set(); const controls=new Set(); const imports=[]
  function visit(node) {
    if(ts.isImportDeclaration(node)) imports.push(node.moduleSpecifier.text)
    if(ts.isCallExpression(node)) calls.add(node.expression.getText(syntax))
    if(ts.isJsxAttribute(node)&&['label','title','placeholder','aria-label'].includes(node.name.getText(syntax))&&node.initializer&&ts.isStringLiteral(node.initializer)) controls.add(node.initializer.text)
    if((ts.isFunctionDeclaration(node)||ts.isInterfaceDeclaration(node)||ts.isTypeAliasDeclaration(node)||ts.isClassDeclaration(node))&&node.name) {
      const line=syntax.getLineAndCharacterOfPosition(node.getStart(syntax)).line+1
      const comment=(ts.getJSDocCommentsAndTags(node)||[]).map(c=>c.getText(syntax)).join('\n')
      declarations.push({name:node.name.text,kind:ts.SyntaxKind[node.kind],line,parameters:node.parameters?.map(p=>p.getText(syntax))||[],members:node.members?.map(m=>m.getText(syntax).split(/[{}]/)[0].trim()).filter(Boolean)||(ts.isTypeAliasDeclaration(node)?[node.type.getText(syntax)]:[]),comment})
    }
    if(ts.isVariableDeclaration(node)&&node.initializer&&(ts.isArrowFunction(node.initializer)||ts.isFunctionExpression(node.initializer))&&ts.isIdentifier(node.name)) {
      const fn=node.initializer;
      declarations.push({name:node.name.text,kind:'ArrowFunction / FunctionExpression',line:syntax.getLineAndCharacterOfPosition(node.getStart(syntax)).line+1,parameters:fn.parameters.map(p=>p.getText(syntax)),members:fn.type?['Retorno: '+fn.type.getText(syntax)]:[],comment:(ts.getJSDocCommentsAndTags(node.parent.parent)||[]).map(c=>c.getText(syntax)).join('\n')});
    }
    ts.forEachChild(node,visit)
  }
  visit(syntax)
  if(declarations.length) frontend.push({source:path.relative(root,file).replaceAll('\\','/'),declarations,calls:[...calls],controls:[...controls],imports})
}
shell('tecnica','frontend.html','Frontend: componentes, hooks, contratos e navegacao','Inventario dos componentes e funcoes TypeScript, com origem, controles e pontos de integracao.',`<section><h2>O que e e para que serve</h2><p>O Portal React apresenta os cadastros, conversas, indicadores e decisoes. Componentes de pagina organizam a interface; hooks integram estado remoto; utilitarios e contratos tipados apoiam formularios e navegacao.</p><h2>Quem utiliza</h2>${list(['Portal/chat: consumo direto das telas.','CLI: nao executa os componentes React; consome configuracao e contratos fornecidos pela infraestrutura.','MAF: produz estados e resultados que o frontend apresenta, sem depender de uma pagina aberta.'])}<p>Foram catalogados ${frontend.length} arquivos com declaracoes nomeadas. Arquivos de teste foram excluidos. As paginas e funcoes abaixo nao sao uma prova de que todo ramo tenha sido executado.</p></section>${frontend.map(f=>`<section id="${hash(f.source)}"><h2>${escape(f.source.replace('src/frontend/src/',''))}</h2><p>${sourceLink(f.source,1,3)}</p>${table(['Declaracao','Tipo','Contrato','Documentacao da fonte'],f.declarations.map(d=>[code(d.name),escape(d.kind),d.parameters.map(code).join('<br>')+(d.members.length?'<br>Membros: '+d.members.map(code).join(', '):''),escape(d.comment.replace(/^\/\*\*|\*\/$/g,'').replace(/^\s*\*\s?/gm,''))]))}${f.controls.length?`<h3>Controles e textos declarados</h3>${list(f.controls)}`:''}<details><summary>Dependencias e chamadas da implementacao</summary><h3>Imports</h3>${list(f.imports)}<h3>Chamadas</h3><div class="tokens">${f.calls.map(code).join(' ')}</div></details></section>`).join('')}`)
for(const f of frontend) for(const d of f.declarations) search.push({title:d.name,kind:'Frontend',text:f.source+' '+d.kind+' '+d.members.join(' '),url:'documentacao-tecnica/frontend.html#'+hash(f.source)})

const endpointText=await fs.readFile(path.join(root,'docs/documentacao-tecnica/catalogo-de-endpoints.md'),'utf8')
const endpointRows=endpointText.split(/\r?\n/).filter(l=>/^\| (GET|POST|PUT|PATCH|DELETE|HEAD|OPTIONS) \|/.test(l)).map(l=>l.split('|').slice(1,-1).map(c=>c.trim().replaceAll('`','')))
shell('tecnica','endpoints.html','Endpoints, contratos HTTP e origem','Superficie declarada dos controllers da API e do RAG, com metodo, rota, acao e fonte.',`<section><h2>O que e e para que serve</h2><p>Este catalogo permite encontrar o controller que recebe uma operacao do Portal ou de uma integracao. A autorizacao efetiva tambem depende de middleware, policies, escopo e validacoes do caso de uso.</p><h2>Quem utiliza</h2>${list(['Portal/chat: envia pedidos pelos contratos de integracao.','CLI: pode consumir os contratos pelas tools e bridges autorizadas.','MAF: utiliza casos de uso e infraestrutura compartilhados; nao precisa chamar todos os endpoints HTTP.'])}</section><section><h2>Rotas declaradas</h2>${table(['Metodo','Rota','Acao','Fonte'],endpointRows.map(r=>r.map(code)))}</section>`)

shell('tecnica','index.html','Documentacao tecnica detalhada do Workflow AI','Arquitetura, processos, frontend e backend classe a classe, com contratos, efeitos e referencias ao codigo.',`<section><h2>O que este documento cobre</h2><p>O documento acompanha o checkout atual: hosts, bibliotecas, processos de negocio, integrações, recuperacao de conhecimento, revisao de codigo e indicadores MongoDB. Cada tipo do backend possui uma pagina propria; componentes e funcoes do frontend possuem inventario por arquivo.</p><div class="stats"><div><strong>${stats.types}</strong><span>tipos do backend</span></div><div><strong>${stats.methods}</strong><span>metodos explicitos</span></div><div><strong>${stats.properties}</strong><span>propriedades e parametros primarios</span></div><div><strong>${stats.projects}</strong><span>projetos .NET</span></div></div></section><section><h2>Como ler</h2><ol class="steps"><li><h3>Entender a arquitetura</h3><p><a href="arquitetura-geral.html">Abra as fronteiras entre Portal, API, Worker, MAF, RAG e banco.</a></p></li><li><h3>Escolher o processo</h3><p>Leia entradas, decisoes, persistencia e tratamento de falhas do fluxo.</p></li><li><h3>Abrir a classe</h3><p><a href="classes.html">Localize o tipo pelo indice ou pela busca.</a> Cada ficha apresenta o que e, para que serve, quem utiliza, metodos, propriedades, dependencias e referencia de origem.</p></li><li><h3>Voltar ao uso operacional</h3><p><a href="../manual/index.html">O guia passo a passo explica os controles e resultados esperados do operador.</a></p></li></ol></section><section><h2>Processos detalhados</h2><div class="cards">${processes.map(p=>`<a class="card" href="${p.file}"><h3>${escape(p.title)}</h3><p>${escape(p.what)}</p></a>`).join('')}</div></section><section><h2>Projeto a projeto</h2>${table(['Projeto','Tipos','Responsabilidade'],projects.map(p=>[`<a href="${projectFile(p)}">${escape(shortProject(p))}</a>`,String(types.filter(t=>t.Project===p).length),escape(projectNotes[shortProject(p)]?.what||'')]))}</section><section><h2>Limites da evidencia</h2><p>O catalogo estrutural e extraido de sintaxe C# e TypeScript. Ele nao executa branches, serializers ou resolucao dinamica de servicos. Referencias lexicais nao sao um grafo de chamadas garantido. As paginas dos processos explicam os fluxos efetivos e as fichas apontam as fontes para verificacao.</p><p>Documentacao de banco do produto permanece em docs/peoplebudget/database. Ela nao comprova schema nem indice aplicado num tenant. O acervo workflowai permanece fora da rodada de indexacao, conforme decisao do operador.</p></section>`)

const existing=await fs.readdir(path.join(docs,'documentacao-tecnica'))
const generatedPaths=new Set(writes.map(([file])=>file))
for(const filename of existing.filter(f=>f.endsWith('.html')&&!generatedPaths.has(path.join(docs,'documentacao-tecnica',f)))) {
  const group=filename.match(/^projeto-application--(.+)\.html$/)?.[1]
  const selected=group?types.filter(t=>t.Project.endsWith('.Application')&&(group==='raiz-do-projeto'?path.dirname(t.Source).endsWith('.Application'):t.Source.toLowerCase().includes('/'+group.replaceAll('-','')+'/'))):[]
  shell('tecnica',filename,group?'Application: '+group:'Referencia tecnica atualizada','Navegacao atualizada a partir do codigo do checkout.',`<section><h2>Referencia atual</h2><p><a href="projeto-application.html">Abrir o projeto Application completo</a> · <a href="classes.html">Abrir todas as classes</a></p>${selected.length?table(['Tipo','Responsabilidade','Fonte'],selected.map(t=>[`<a href="${t.Page}">${code(t.Name)}</a>`,escape(purposeOf(t)),escape(t.Source)])):'<p>Consulte o indice completo para localizar o contrato pelo nome atual, em vez de usar uma contagem ou descricao historica.</p>'}</section>`)
}
// Guia de skills, agentes e tools: a fonte editorial e o Markdown ao lado do HTML gerado.
const inlineMd = text => escape(text)
  .replace(/`([^`]+)`/g,'<code>$1</code>')
  .replace(/\*\*([^*]+)\*\*/g,'<strong>$1</strong>')
  .replace(/\[([^\]]+)\]\(([^)\s]+)\)/g,(_,label,href)=>`<a href="${href.replace(/\.md(#|$)/,'.html$1')}">${label}</a>`)
function markdownToHtml(source) {
  const lines=source.replace(/\r\n/g,'\n').split('\n'), out=[]
  let i=0
  const isTableRow=l=>/^\s*\|.*\|\s*$/.test(l)
  while(i<lines.length) {
    const line=lines[i]
    if(/^```/.test(line)) { const body=[]; i++; while(i<lines.length&&!/^```/.test(lines[i])) body.push(lines[i++]); i++; out.push(`<pre><code>${escape(body.join('\n'))}</code></pre>`); continue }
    const heading=line.match(/^(#{1,4})\s+(.*)$/)
    if(heading) { const level=Math.max(2,heading[1].length); if(heading[1].length>1) out.push(`<h${level}>${inlineMd(heading[2])}</h${level}>`); i++; continue }
    if(isTableRow(line)&&i+1<lines.length&&/^\s*\|[\s:|-]+\|\s*$/.test(lines[i+1])) {
      const cells=l=>l.trim().replace(/^\||\|$/g,'').split('|').map(c=>c.trim())
      const head=cells(line); i+=2; const rows=[]
      while(i<lines.length&&isTableRow(lines[i])) rows.push(cells(lines[i++]).map(inlineMd))
      out.push(table(head,rows)); continue
    }
    if(/^\s*([-*]|\d+\.)\s+/.test(line)) {
      const ordered=/^\s*\d+\./.test(line), items=[]
      while(i<lines.length&&/^\s*([-*]|\d+\.)\s+/.test(lines[i])) { let item=lines[i++].replace(/^\s*([-*]|\d+\.)\s+/,''); while(i<lines.length&&/^\s{2,}\S/.test(lines[i])&&!/^\s*([-*]|\d+\.)\s+/.test(lines[i])) item+=' '+lines[i++].trim(); items.push(`<li>${inlineMd(item)}</li>`) }
      out.push(ordered?`<ol>${items.join('')}</ol>`:`<ul>${items.join('')}</ul>`); continue
    }
    if(/^>\s?/.test(line)) { const quote=[]; while(i<lines.length&&/^>\s?/.test(lines[i])) quote.push(lines[i++].replace(/^>\s?/,'')); out.push(`<blockquote><p>${inlineMd(quote.join(' '))}</p></blockquote>`); continue }
    if(!line.trim()) { i++; continue }
    const paragraph=[]; while(i<lines.length&&lines[i].trim()&&!/^(#{1,4}\s|```|>|\s*([-*]|\d+\.)\s)/.test(lines[i])&&!isTableRow(lines[i])) paragraph.push(lines[i++].trim())
    out.push(`<p>${inlineMd(paragraph.join(' '))}</p>`)
  }
  return out.join('\n')
}
const guideSource=await fs.readFile(path.join(root,'docs/documentacao-tecnica/guia-skills-agentes-tools.md'),'utf8')
shell('tecnica','guia-skills-agentes-tools.html','Guia de skills, agentes e tools','Como chamar cada skill e cada agente, no Portal e no harness, e como a skill chama as tools do gateway MCP, com exemplos de pedido e de argumentos.',`<section>${markdownToHtml(guideSource)}</section>`)

put('assets/search-index.js','window.WORKFLOW_DOCS_INDEX = '+JSON.stringify(search)+';')
put('manual/README.md','# Guia do usuario em HTML\n\nAbra [index.html](index.html). O guia possui navegacao, busca, imagens locais, passos por modulo e ligacoes com as classes da documentacao tecnica.\n')
put('documentacao-tecnica/coverage.json',JSON.stringify({...stats,frontendFiles:frontend.length,frontendDeclarations:frontend.reduce((n,f)=>n+f.declarations.length,0),endpoints:endpointRows.length,revision,classes:types.map(t=>({name:t.FullName,source:t.Source,line:t.Line,page:t.Page}))},null,2))
// A data de revisao muda todo dia; arquivo cujo unico diff seria essa data fica como esta.
const withoutRevision=text=>text.replace(/\r\n/g,'\n').replace(/Revisao \d{2}\/\d{2}\/\d{4}/g,'Revisao').replace(/"revision": "[^"]*"/,'"revision": ""')
let unchanged=0
// Um arquivo pode ser posto mais de uma vez (substituto generico e depois a pagina real): vale o ultimo.
const finalWrites=[...new Map(writes).entries()]
for(let i=0;i<finalWrites.length;i+=32) await Promise.all(finalWrites.slice(i,i+32).map(async([file,text])=>{
  const current=await fs.readFile(file,'utf8').catch(()=>null)
  if(current!==null&&withoutRevision(current)===withoutRevision(text)){unchanged++;return}
  await fs.mkdir(path.dirname(file),{recursive:true});await fs.writeFile(file,text,'utf8')
}))
console.log(JSON.stringify({...stats,frontendFiles:frontend.length,endpoints:endpointRows.length,htmlFiles:writes.filter(([p])=>p.endsWith('.html')).length,unchanged}))

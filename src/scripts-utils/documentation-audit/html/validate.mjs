import fs from 'node:fs/promises'
import path from 'node:path'
import { createRequire } from 'node:module'
import crypto from 'node:crypto'
import { modules } from './modules.mjs'
import { processes, classNotes } from './technical-content.mjs'
const root=process.cwd(), docs=path.join(root,'docs')
const require=createRequire(path.join(root,'src/frontend/package.json'))
const { parse }=require('parse5')
const inventory=JSON.parse(await fs.readFile(path.join(root,'storage/documentation-html/backend-inventory.json'),'utf8'))
const coverage=JSON.parse(await fs.readFile(path.join(docs,'documentacao-tecnica/coverage.json'),'utf8'))
const errors=[], warnings=[], pages=new Map(), links=[]
const figures=JSON.parse(await fs.readFile(new URL('./figures.json',import.meta.url),'utf8'))
for(const f of figures) {
  const bytes=await fs.readFile(path.join(docs,'manual/assets/capturas',f.file))
  if(crypto.createHash('sha256').update(bytes).digest('hex')!==f.sha256)errors.push('Captura difere da origem registrada: '+f.file)
  if(!f.capturedAt||!f.route||!f.alt||f.width<1000||f.height<600)errors.push('Metadados incompletos: '+f.file)
}
async function scan(dir) {
  for(const entry of await fs.readdir(dir,{withFileTypes:true})) {
    const file=path.join(dir,entry.name)
    if(entry.isDirectory()) await scan(file)
    else if(entry.name.endsWith('.html')) {
      const html=await fs.readFile(file,'utf8'), ids=new Set(), headings=[], captures=[]
      const dom=parse(html)
      function walk(n) {
        const attrs=Object.fromEntries((n.attrs||[]).map(a=>[a.name,a.value]))
        if(attrs['data-capture'])captures.push(attrs['data-capture'])
        if(attrs.id) { if(ids.has(attrs.id)) errors.push(`Id duplicado: ${path.relative(docs,file)}#${attrs.id}`);ids.add(attrs.id) }
        if(n.tagName==='h2') headings.push(n.childNodes?.map(c=>c.value||'').join(''))
        for(const key of ['href','src']) if(attrs[key]&&!/^(?:[a-z]+:|\/\/)/i.test(attrs[key])) links.push({file,value:attrs[key]})
        for(const child of n.childNodes||[]) walk(child)
      }
      walk(dom);pages.set(file,{ids,headings,captures})
    }
  }
}
await scan(path.join(docs,'manual'));await scan(path.join(docs,'documentacao-tecnica'))
const checked=new Map()
for(const {file,value} of links) {
  const [url,fragment]=value.split('#'), clean=decodeURIComponent(url.split('?')[0]), target=path.resolve(path.dirname(file),clean||path.basename(file))
  if(!checked.has(target)) checked.set(target,await fs.stat(target).then(()=>true,()=>false))
  if(!checked.get(target)) errors.push(`Link inexistente: ${path.relative(docs,file)} -> ${value}`)
  else if(fragment&&pages.has(target)&&!pages.get(target).ids.has(decodeURIComponent(fragment))) errors.push(`Ancora inexistente: ${path.relative(docs,file)} -> ${value}`)
}
for(const m of modules) {
  const file=path.join(docs,'manual',m.id+'.html'), page=pages.get(file)
  for(const id of ['o-que-e','para-que-serve','quem-utiliza','funcionalidade','passo-a-passo','erros']) if(!page?.ids.has(id))errors.push(`Secao ausente: ${m.id}#${id}`)
  if(!figures.some(f=>f.module===m.id))errors.push('Modulo sem captura real: '+m.id)
  for(const f of figures.filter(f=>f.module===m.id))if(!page?.captures.includes(f.file))errors.push(`Captura fora do guia: ${m.id}: ${f.file}`)
  const source=path.join(root,'src/frontend/src/pages',m.source)
  if(!await fs.stat(source).then(()=>true,()=>false)) warnings.push(`Fonte do modulo nao encontrada: ${m.id}: ${m.source}`)
}
const names=new Set(inventory.Types.map(t=>t.Name))
for(const name of Object.keys(classNotes)) if(!names.has(name))errors.push('Nota de classe sem fonte: '+name)
for(const p of processes) for(const name of p.classes)if(!names.has(name))warnings.push(`Processo ${p.id}: classe sem declaracao C#: ${name}`)
if(coverage.types!==inventory.Types.length || coverage.classes.length!==inventory.Types.length)errors.push('Cobertura de tipos divergente')
for(const t of coverage.classes)if(!pages.has(path.join(docs,'documentacao-tecnica',t.page)))errors.push('Ficha de tipo ausente: '+t.name)
const report={pages:pages.size,links:links.length,uniqueTargets:checked.size,types:coverage.types,methods:coverage.methods,modules:modules.length,screenshots:coverage.screenshots,errors:[...new Set(errors)],warnings:[...new Set(warnings)]}
await fs.writeFile(path.join(root,'storage/documentation-html/validation.json'),JSON.stringify(report,null,2))
console.log(JSON.stringify(report,null,2));if(errors.length)process.exitCode=1

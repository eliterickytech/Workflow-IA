import fs from 'node:fs/promises'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
import { spawn } from 'node:child_process'
const root=process.cwd(), output=path.join(root,'storage/documentation-html/previews',String(Date.now()))
await fs.mkdir(output,{recursive:true})
console.log('Capturas: '+path.relative(root,output))
const executable='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
const coverage=JSON.parse(await fs.readFile(path.join(root,'docs/documentacao-tecnica/coverage.json'),'utf8'))
const composer=coverage.classes.find(c=>c.name.endsWith('.MafAgentComposer')).page
for(const [id,file,anchor] of [['manual','docs/manual/index.html',''],['configuracao','docs/manual/02-configuracao-pessoal.html',''],['tecnico','docs/documentacao-tecnica/index.html',''],['classe','docs/documentacao-tecnica/'+composer,'']]) {
  const args=['--headless','--disable-gpu','--no-first-run','--no-default-browser-check','--disable-background-networking','--hide-scrollbars','--allow-file-access-from-files','--window-size=1440,1100','--virtual-time-budget=3000','--user-data-dir='+path.join(output,'profile-'+id+'-'+Date.now()),'--screenshot='+path.join(output,id+'.png'),pathToFileURL(path.join(root,file)).href+anchor]
  await new Promise((resolve,reject)=>{
    const child=spawn(executable,args,{windowsHide:true,stdio:['ignore','pipe','pipe']}),timer=setTimeout(()=>{child.kill();reject(Error('Timeout ao renderizar '+id))},45000)
    let diagnostics='';child.stderr.on('data',chunk=>{diagnostics+=chunk.toString()})
    child.once('error',e=>{clearTimeout(timer);reject(e)});child.once('exit',code=>{clearTimeout(timer);code===0?resolve():reject(Error('Navegador saiu '+code+': '+diagnostics.slice(-1000)))})
  })
  let stat
  for(let attempt=0;attempt<100;attempt++) { stat=await fs.stat(path.join(output,id+'.png')).catch(()=>null);if(stat)break;await new Promise(r=>setTimeout(r,100)) }
  if(!stat)throw Error('Captura nao produzida: '+id)
  console.log(id+': '+stat.size+' bytes')
}

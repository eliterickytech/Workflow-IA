# SDD: requisitos, implementacao por escopo e decisao humana

O SDD comeca pelo RequirementsAnalyst. Nao depende de ProductOwner, SystemsArchitect nem RoundtableFacilitator.

1. Leia a ISSUE atual, seus anexos e o refinamento existente. O runtime informa a certeza persistida pelo Refinamento do Portal (mesma metrica Certeza da IA), identificador, versao, data e documentos.
2. Com documentacao aderente e certeza >= 80%, valide e reutilize o conteudo. Nao refaca entrevista, documento tecnico nem analise arquitetural. Abaixo de 80%, ou sem documentacao/medicao, complete os requisitos e cenarios necessarios nesta mesma etapa. Nao invente uma porcentagem para liberar o fluxo. Registre divergencias, lacunas e propostas para decisao humana.
3. Emita scope somente com backend e/ou frontend, e subprojetos com nomes exatos do catalogo. Backend e frontend sao rotas independentes; quando ambos forem impactados, seguem simultaneamente apos aprovacao humana do handoff. Nao ha fallback silencioso para backend quando o escopo estiver indefinido: esclareca o escopo com o humano nesta etapa.
4. Cada implementador prepara sua branch, seleciona seus CAs e detalha tarefas no proprio plans/{ordem}-{agente}/plan.md. Nao atribua todo o plano ao backend. Criterios compartilhados exigem a contribuicao e evidencia de cada agente. Aprovacao do plano e handoff sao individuais por etapa.
5. Os dois ramos convergem antes do CodeReviewer. So avance quando todos os ramos acionados tiverem seu handoff aprovado. O ProductOwnerFinal recebe a revisao conjunta. Pendencias sao parecer tecnico; somente humanos decidem ajustar, continuar ou rejeitar.

O limite de 80% e do reaproveitamento no SDD. Nao altera a regra de publicacao do Refinamento (100% ou consentimento humano para publicacao parcial).
